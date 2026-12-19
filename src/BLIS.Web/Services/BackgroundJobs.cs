using BLIS.Web.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Services;

public class BackupService(IDbContextFactory<AppDbContext> factory, IConfiguration config, IWebHostEnvironment env, ILogger<BackupService> log)
{
    public string BackupDir
    {
        get
        {
            var dir = config["Backup:Directory"];
            if (string.IsNullOrWhiteSpace(dir)) dir = Path.Combine(env.ContentRootPath, "Backups");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    /// <summary>Creates a database backup file and returns its path.</summary>
    public async Task<string> BackupNowAsync()
    {
        await using var db = await factory.CreateDbContextAsync();
        var stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string file;
        if (db.Database.IsSqlite())
        {
            file = Path.Combine(BackupDir, $"blis_{stamp}.db");
            await db.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", file);
        }
        else
        {
            // SQL Server writes the file on the database server machine.
            file = Path.Combine(BackupDir, $"blis_{stamp}.bak");
            // The database name cannot be a SQL parameter, so validate it strictly; the file path is parameterized.
            var name = new SqlConnectionStringBuilder(db.Database.GetConnectionString()).InitialCatalog;
            if (!System.Text.RegularExpressions.Regex.IsMatch(name, "^[A-Za-z0-9_\\-]+$"))
                throw new InvalidOperationException("Unsupported database name for backup: " + name);
            var sql = "BACKUP DATABASE [" + name + "] TO DISK = {0} WITH INIT";
            await db.Database.ExecuteSqlRawAsync(sql, file);
        }
        log.LogInformation("Backup created: {File}", file);
        return file;
    }

    public void Cleanup(int keepDays)
    {
        foreach (var f in Directory.GetFiles(BackupDir, "blis_*"))
            if (File.GetCreationTime(f) < DateTime.Now.AddDays(-keepDays))
                try { File.Delete(f); } catch { /* ignore */ }
    }

    public IEnumerable<FileInfo> List() => new DirectoryInfo(BackupDir).GetFiles("blis_*").OrderByDescending(f => f.CreationTime);
}

/// <summary>Business notifications to Telegram (enrollments, absences, fee reminders).</summary>
public class NotificationService(IDbContextFactory<AppDbContext> factory, TelegramService telegram, SettingsService settings, FinanceService finance)
{
    public const string TagNewStudent = "#សិស្សចុះឈ្មោះថ្មី";
    public const string TagPayment = "#សិស្សបង់ប្រាក់";

    /// <summary>New registration (public form or office form): lists every course chosen, each with its own study time.</summary>
    public async Task NewApplicationAsync(EnrollmentApplication a)
    {
        if (!await settings.GetBoolAsync(SettingsService.TelegramNotifyEnrollment, true)) return;
        await using var db = await factory.CreateDbContextAsync();
        var lines = a.CourseLines();
        var ids = lines.Select(l => l.CourseId).ToList();
        var courses = await db.Courses.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        var text = CoursesText(lines.Select(l => (courses.GetValueOrDefault(l.CourseId), l.StudyTime)), a.StudyTime);
        await telegram.SendMessageAsync(NewStudentText(Name(a.NameKh, a.LastName, a.FirstName), a.Gender, a.DateOfBirth,
            a.ParentPhone, a.ParentPhone2, text), TelegramGroup.Enrollment);
    }

    /// <summary>Student added directly on the Students page (no application).</summary>
    public async Task NewStudentAsync(Student s)
    {
        if (!await settings.GetBoolAsync(SettingsService.TelegramNotifyEnrollment, true)) return;
        await using var db = await factory.CreateDbContextAsync();
        var text = CoursesText(await StudentCourses(db, s.Id, null), s.StudyTime);
        await telegram.SendMessageAsync(NewStudentText(Name(s.NameKh, s.LastName, s.FirstName), s.Gender, s.DateOfBirth,
            s.ParentPhone, s.ParentPhone2, text), TelegramGroup.Enrollment);
    }

    /// <summary>One or more payments of the same student recorded together (fees page or enrollment): one message with the total.</summary>
    public async Task PaymentAsync(params int[] paymentIds)
    {
        if (paymentIds.Length == 0 || !await settings.GetBoolAsync(SettingsService.TelegramNotifyPayment, true)) return;
        await using var db = await factory.CreateDbContextAsync();
        var ps = await db.Payments.AsNoTracking().Include(x => x.Fee!).ThenInclude(f => f.Student)
            .Include(x => x.Fee!).ThenInclude(f => f.Course).Where(x => paymentIds.Contains(x.Id)).OrderBy(x => x.Id).ToListAsync();
        var s = ps.FirstOrDefault()?.Fee?.Student;
        if (s == null) return;
        var courseIds = ps.Select(p => p.Fee!.CourseId).Where(id => id != null).Select(id => id!.Value).Distinct().ToList();
        var courses = courseIds.Count > 0 ? await StudentCourses(db, s.Id, courseIds) : await StudentCourses(db, s.Id, null);
        await telegram.SendMessageAsync(PaymentText(Name(s.NameKh, s.LastName, s.FirstName), s.Gender, s.DateOfBirth,
            s.ParentPhone, s.ParentPhone2, CoursesText(courses, s.StudyTime), PaidMonth(ps[0].Fee!), ps.Sum(p => p.Amount)), TelegramGroup.Payment);
    }

    /// <summary>A student's courses with the study time of each (only the given courses, or all active ones).</summary>
    private static async Task<List<(Course? course, string time)>> StudentCourses(AppDbContext db, int studentId, List<int>? only)
    {
        var q = db.CourseEnrollments.AsNoTracking().Include(e => e.Course).Where(e => e.StudentId == studentId);
        q = only != null ? q.Where(e => only.Contains(e.CourseId)) : q.Where(e => e.Status == EnrollmentStatus.Active);
        var list = await q.OrderBy(e => e.Id).ToListAsync();
        var result = list.GroupBy(e => e.CourseId).Select(g => g.Last()).Select(e => (e.Course, e.StudyTime)).ToList();
        if (only != null)
            foreach (var id in only.Where(id => list.All(e => e.CourseId != id)))
                result.Add((await db.Courses.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id), ""));
        return result!;
    }

    /// <summary>"Course (time)" for one course; a bulleted list when the student takes several.</summary>
    private static string CoursesText(IEnumerable<(Course? course, string time)> items, string fallbackTime)
    {
        var list = items.ToList();
        if (list.Count == 0) return CourseText(null, fallbackTime);
        if (list.Count == 1) return CourseText(list[0].course, string.IsNullOrWhiteSpace(list[0].time) ? fallbackTime : list[0].time);
        return string.Concat(list.Select(x => "\n• " + CourseText(x.course, x.time)));
    }

    private static string Name(string kh, string last, string first)
    {
        var latin = $"{last} {first}".Trim();
        return string.IsNullOrWhiteSpace(kh) ? latin : (latin.Length > 0 ? $"{kh} ({latin})" : kh);
    }

    private static string CourseText(Course? c, string studyTime)
    {
        var name = c == null ? "" : (string.IsNullOrWhiteSpace(c.NameKh) ? c.Name : c.NameKh);
        if (!string.IsNullOrWhiteSpace(studyTime)) name = name.Length > 0 ? $"{name} ({studyTime})" : studyTime;
        return name.Length > 0 ? name : "-";
    }

    /// <summary>The month a fee is for: the "MM/yyyy" in its description (monthly courses), otherwise its due month.</summary>
    public static string PaidMonth(Fee f)
    {
        var m = System.Text.RegularExpressions.Regex.Match(f.Description ?? "", @"\b(0?[1-9]|1[0-2])/(\d{4})\b");
        return m.Success ? $"{int.Parse(m.Groups[1].Value):00}/{m.Groups[2].Value}" : f.DueDate.ToString("MM/yyyy");
    }

    private static string Lines(string tag, string name, Gender g, DateTime? dob, string phone, string phone2, string course)
    {
        var phones = string.Join(" / ", new[] { phone, phone2 }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return $"{tag}\n" +
               $"ឈ្មោះ: <b>{TelegramService.Esc(name)}</b>\n" +
               $"ភេទ: {(g == Gender.Female ? "ស្រី" : "ប្រុស")}\n" +
               $"ថ្ងៃខែឆ្នាំកំណើត: {(dob is { } d ? d.ToString("dd/MM/yyyy") : "-")}\n" +
               $"លេខទូរសព្ទ័អាណាព្យាបាល: {TelegramService.Esc(phones.Length > 0 ? phones : "-")}\n" +
               $"វគ្គសិក្សា: {TelegramService.Esc(course)}";
    }

    public const string TagUnpaid = "#សិស្សមិនទាន់បង់ប្រាក់";

    public static string UnpaidText(string name, Gender g, DateTime? dob, string phone, string phone2, string course, string month, decimal balance, DateTime dueDate)
        => Lines(TagUnpaid, name, g, dob, phone, phone2, course) +
           $"\nបង់សម្រាប់ខែ: {TelegramService.Esc(month)}\nទឹកប្រាក់: <b>${balance:#,##0.00}</b>" +
           $"\nថ្ងៃកំណត់បង់: {dueDate:dd/MM/yyyy}" + (dueDate < DateTime.Today ? " ⚠️ ហួសកំណត់" : "");

    public static string NewStudentText(string name, Gender g, DateTime? dob, string phone, string phone2, string course)
        => Lines(TagNewStudent, name, g, dob, phone, phone2, course);

    public static string PaymentText(string name, Gender g, DateTime? dob, string phone, string phone2, string course, string month, decimal amount)
        => Lines(TagPayment, name, g, dob, phone, phone2, course) +
           $"\nបង់សម្រាប់ខែ: {TelegramService.Esc(month)}\nទឹកប្រាក់: <b>${amount:#,##0.00}</b>";

    private async Task<bool> AlreadySent(AppDbContext db, string kind, string key)
        => await db.NotificationLogs.AnyAsync(n => n.Kind == kind && n.RefKey == key);

    /// <summary>Students absent N or more times in the last 7 days (sent once per student per day).</summary>
    public async Task CheckAbsencesAsync()
    {
        if (!await settings.GetBoolAsync(SettingsService.TelegramNotifyAbsence, true)) return;
        var threshold = await settings.GetIntAsync(SettingsService.AbsenceThreshold, 3);
        await using var db = await factory.CreateDbContextAsync();
        var since = DateTime.Today.AddDays(-7);
        var rows = await db.Attendance.Where(a => a.Date >= since && a.Status == AttendanceStatus.Absent)
            .GroupBy(a => a.StudentId).Select(g => new { g.Key, Count = g.Count() }).Where(x => x.Count >= threshold).ToListAsync();
        if (rows.Count == 0) return;
        var lines = new List<string>();
        foreach (var r in rows)
        {
            var key = $"{r.Key}:{DateTime.Today:yyyyMMdd}";
            if (await AlreadySent(db, "absence", key)) continue;
            var s = await db.Students.Include(x => x.Class).FirstAsync(x => x.Id == r.Key);
            lines.Add($"• {TelegramService.Esc(s.Display)} ({TelegramService.Esc(s.Class?.Name)}) — {r.Count} ដង | ☎ {TelegramService.Esc(s.ParentPhone)}");
            db.NotificationLogs.Add(new NotificationLog { Kind = "absence", RefKey = key });
        }
        if (lines.Count == 0) return;
        var (ok, _) = await telegram.SendMessageAsync($"⚠️ <b>សិស្សអវត្តមានញឹកញាប់ (៧ ថ្ងៃចុងក្រោយ)</b>\n<b>Repeated absences (last 7 days)</b>\n\n{string.Join("\n", lines)}", TelegramGroup.Absence);
        if (ok) await db.SaveChangesAsync();
    }

    /// <summary>Daily #សិស្សមិនទាន់បង់ប្រាក់: one block per unpaid fee due within N days or overdue (sent once per day).</summary>
    public async Task FeeRemindersAsync()
    {
        if (!await settings.GetBoolAsync(SettingsService.TelegramNotifyFees, true)) return;
        var days = await settings.GetIntAsync(SettingsService.FeeReminderDays, 3);
        await using var db = await factory.CreateDbContextAsync();
        var key = DateTime.Today.ToString("yyyyMMdd");
        if (await AlreadySent(db, "fees", key)) return;
        var limit = DateTime.Today.AddDays(days);
        var fees = await db.Fees.Include(f => f.Student).Include(f => f.Course).Include(f => f.Payments).Where(f => f.DueDate <= limit).ToListAsync();
        var due = fees.Where(f => f.Balance > 0 && f.Student != null).OrderBy(f => f.DueDate).ThenBy(f => f.Student!.StudentCode).ToList();
        if (due.Count == 0) return;
        var ids = due.Select(f => f.StudentId).Distinct().ToList();
        var enrollments = await db.CourseEnrollments.AsNoTracking().Include(e => e.Course).Where(e => ids.Contains(e.StudentId)).ToListAsync();
        var blocks = due.Select(f =>
        {
            var s = f.Student!;
            var mine = enrollments.Where(e => e.StudentId == s.Id).OrderByDescending(e => e.Id).ToList();
            // The fee's own course (with that course's study time); a fee without a course shows the student's latest course.
            var e = f.CourseId != null ? mine.FirstOrDefault(x => x.CourseId == f.CourseId) : mine.FirstOrDefault();
            var time = string.IsNullOrWhiteSpace(e?.StudyTime) ? s.StudyTime : e!.StudyTime;
            return UnpaidText(Name(s.NameKh, s.LastName, s.FirstName), s.Gender, s.DateOfBirth, s.ParentPhone, s.ParentPhone2,
                CourseText(f.Course ?? e?.Course, time), PaidMonth(f), f.Balance, f.DueDate);
        }).ToList();
        // Telegram allows 4096 characters per message: put as many students as fit in each message.
        var ok = true;
        var sb = new System.Text.StringBuilder();
        foreach (var b in blocks)
        {
            if (sb.Length > 0 && sb.Length + b.Length + 2 > 3800) { ok &= (await telegram.SendMessageAsync(sb.ToString(), TelegramGroup.Unpaid)).ok; sb.Clear(); }
            if (sb.Length > 0) sb.Append("\n\n");
            sb.Append(b);
        }
        if (sb.Length > 0) ok &= (await telegram.SendMessageAsync(sb.ToString(), TelegramGroup.Unpaid)).ok;
        if (ok)
        {
            db.NotificationLogs.Add(new NotificationLog { Kind = "fees", RefKey = key });
            await db.SaveChangesAsync();
        }
    }

    public const string TagAbsent = "#សិស្សអវត្តមាន";
    public const string TagFinance = "#ចំណូលចំណាយប្រចាំខែ";

    /// <summary>
    /// Daily #សិស្សអវត្តមាន: every student marked absent (A) or with permission (P) on the day, grouped by course and time.
    /// Scheduled once per day; <paramref name="force"/> sends again (button in Settings).
    /// </summary>
    public async Task<(bool sent, int count)> DailyAbsencesAsync(DateTime? date = null, bool force = false)
    {
        var day = (date ?? DateTime.Today).Date;
        if (!force && !await settings.GetBoolAsync(SettingsService.TelegramNotifyDailyAbsence, true)) return (false, 0);
        await using var db = await factory.CreateDbContextAsync();
        var key = day.ToString("yyyyMMdd");
        if (!force && await AlreadySent(db, "absent-daily", key)) return (false, 0);
        var next = day.AddDays(1);
        var rows = await db.Attendance.AsNoTracking().Include(a => a.Student).Include(a => a.Course).Include(a => a.Class)
            .Where(a => a.Date >= day && a.Date < next && (a.Status == AttendanceStatus.Absent || a.Status == AttendanceStatus.Permission))
            .ToListAsync();
        rows = rows.Where(a => a.Student != null).ToList();
        if (rows.Count == 0) return (false, 0);
        var ids = rows.Select(r => r.StudentId).Distinct().ToList();
        var enrollments = await db.CourseEnrollments.AsNoTracking().Where(e => ids.Contains(e.StudentId)).ToListAsync();
        string Time(AttendanceRecord r)
        {
            var e = enrollments.Where(x => x.StudentId == r.StudentId && (r.CourseId == null || x.CourseId == r.CourseId)).OrderByDescending(x => x.Id).FirstOrDefault();
            return string.IsNullOrWhiteSpace(e?.StudyTime) ? r.Student!.StudyTime : e!.StudyTime;
        }
        var groups = rows.Select(r => new { r, Group = r.Course != null ? CourseText(r.Course, Time(r)) : (r.Class?.Name is { Length: > 0 } c ? c : CourseText(null, Time(r))) })
            .GroupBy(x => x.Group).OrderBy(g => g.Key).ToList();
        var absent = rows.Count(r => r.Status == AttendanceStatus.Absent);
        var permission = rows.Count - absent;
        var head = $"{TagAbsent}\nថ្ងៃទី: <b>{day:dd/MM/yyyy}</b>\nអវត្តមាន (A): <b>{absent}</b> នាក់ | ច្បាប់ (P): <b>{permission}</b> នាក់";
        var blocks = groups.Select(g =>
            $"📚 <b>{TelegramService.Esc(g.Key)}</b>\n" + string.Join("\n", g.OrderBy(x => x.r.Status).ThenBy(x => x.r.Student!.StudentCode).Select(x =>
            {
                var s = x.r.Student!;
                var phones = string.Join(" / ", new[] { s.ParentPhone, s.ParentPhone2 }.Where(p => !string.IsNullOrWhiteSpace(p)));
                var mark = x.r.Status == AttendanceStatus.Absent ? "❌ អវត្តមាន" : "📝 ច្បាប់";
                return $"• {TelegramService.Esc(Name(s.NameKh, s.LastName, s.FirstName))} — {mark}" +
                       (phones.Length > 0 ? $" | ☎ {TelegramService.Esc(phones)}" : "") +
                       (string.IsNullOrWhiteSpace(x.r.Note) ? "" : $" ({TelegramService.Esc(x.r.Note)})");
            }))).ToList();
        var ok = true;
        var sb = new System.Text.StringBuilder(head);
        foreach (var b in blocks)
        {
            if (sb.Length + b.Length + 2 > 3800) { ok &= (await telegram.SendMessageAsync(sb.ToString(), TelegramGroup.Absence)).ok; sb.Clear(); sb.Append(TagAbsent).Append(" (ត)"); }
            sb.Append("\n\n").Append(b);
        }
        ok &= (await telegram.SendMessageAsync(sb.ToString(), TelegramGroup.Absence)).ok;
        if (ok && !force)
        {
            db.NotificationLogs.Add(new NotificationLog { Kind = "absent-daily", RefKey = key });
            await db.SaveChangesAsync();
        }
        return (ok, rows.Count);
    }

    /// <summary>
    /// #ចំណូលចំណាយប្រចាំខែ: income/expense totals for one month (to <paramref name="until"/> for the month in progress),
    /// followed by the detailed Excel report as a file. Scheduled on the 1st for the month before.
    /// </summary>
    public async Task<(bool ok, string error)> MonthlyFinanceAsync(DateTime month, DateTime? until = null)
    {
        var from = new DateTime(month.Year, month.Month, 1);
        var monthEnd = from.AddMonths(1).AddDays(-1);
        var to = until is { } u && u.Date < monthEnd ? u.Date : monthEnd;
        var m = (await finance.YearAsync(from.Year))[from.Month - 1];
        var label = $"{FinanceService.KhMonths[from.Month - 1]} {from.Year}";
        var partial = to < monthEnd ? $" (ដល់ថ្ងៃ {to:dd/MM/yyyy})" : "";
        string Usd(decimal v) => (v < 0 ? "-" : "") + $"${Math.Abs(v):#,##0.00}";
        var text = $"{TagFinance}\nខែ: <b>{TelegramService.Esc(label)}</b>{partial}\n\n" +
                   $"💰 <b>ចំណូល</b>\n• ថ្លៃសិក្សា: {Usd(m.Tuition)}\n• ចំណូលផ្សេងៗ: {Usd(m.OtherIncome)}\nចំណូលសរុប: <b>{Usd(m.Income)}</b>\n\n" +
                   $"💸 <b>ចំណាយ</b>\n• ប្រាក់ខែគ្រូ: {Usd(m.Salaries)}\n• ចំណាយផ្សេងៗ: {Usd(m.OtherExpense)}\nចំណាយសរុប: <b>{Usd(m.Expense)}</b>\n\n" +
                   $"{(m.Net >= 0 ? "✅" : "⚠️")} សមតុល្យ: <b>{Usd(m.Net)}</b>";
        var (ok, err) = await telegram.SendMessageAsync(text, TelegramGroup.Finance);
        if (!ok) return (false, err);
        var bytes = await finance.ExcelAsync(from, to);
        return await telegram.SendDocumentAsync($"BLIS_finance_{from:yyyy-MM}.xlsx", bytes,
            $"📊 របាយការណ៍ចំណូលចំណាយ {TelegramService.Esc(label)}", TelegramGroup.Finance);
    }

    public async Task<bool> RunOnceAsync(string kind, string key, Func<Task<bool>> action)
    {
        await using var db = await factory.CreateDbContextAsync();
        if (await AlreadySent(db, kind, key)) return false;
        if (!await action()) return false;
        db.NotificationLogs.Add(new NotificationLog { Kind = kind, RefKey = key });
        await db.SaveChangesAsync();
        return true;
    }
}

/// <summary>Exports Excel to Google Drive and optionally posts the link to Telegram.</summary>
public class DriveExportService(ExcelService excel, GoogleDriveService drive, TelegramService telegram, SettingsService settings)
{
    public async Task<(bool ok, string message)> ExportAsync(string kind, string label, DateTime? from = null, DateTime? to = null)
    {
        var bytes = await excel.ExportAsync(kind, from, to);
        var name = $"BLIS_{kind}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        var (ok, link) = await drive.UploadAsync(name, bytes, ExcelService.Mime);
        if (!ok) return (false, link);
        if (await settings.GetBoolAsync(SettingsService.DrivePostToTelegram, true))
            await telegram.SendMessageAsync($"📊 <b>{TelegramService.Esc(label)}</b>\n{TelegramService.Esc(name)}\n🔗 {TelegramService.Esc(link)}");
        return (true, link);
    }
}

/// <summary>Runs daily/monthly jobs: backup, Drive export, Telegram reminders.</summary>
public class SchedulerService(IServiceScopeFactory scopes, ILogger<SchedulerService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
        while (!stoppingToken.IsCancellationRequested)
        {
            try { await TickAsync(); }
            catch (Exception ex) { log.LogError(ex, "Scheduler tick failed"); }
            await Task.Delay(TimeSpan.FromMinutes(10), stoppingToken);
        }
    }

    private async Task TickAsync()
    {
        using var scope = scopes.CreateScope();
        var sp = scope.ServiceProvider;
        var settings = sp.GetRequiredService<SettingsService>();
        var notify = sp.GetRequiredService<NotificationService>();
        var hour = await settings.GetIntAsync(SettingsService.JobHour, 18);

        if (DateTime.Now.Hour < hour) return;
        await notify.CheckAbsencesAsync();

        await notify.DailyAbsencesAsync();

        var today = DateTime.Today.ToString("yyyyMMdd");
        await notify.FeeRemindersAsync();

        if (DateTime.Today.Day == 1 && await settings.GetBoolAsync(SettingsService.TelegramNotifyMonthlyFinance, true))
        {
            var last = DateTime.Today.AddMonths(-1);
            await notify.RunOnceAsync("finance-monthly", last.ToString("yyyyMM"), async () => (await notify.MonthlyFinanceAsync(last)).ok);
        }

        if (await settings.GetBoolAsync(SettingsService.BackupDaily, true))
        {
            var backup = sp.GetRequiredService<BackupService>();
            await notify.RunOnceAsync("backup", today, async () =>
            {
                await backup.BackupNowAsync();
                backup.Cleanup(await settings.GetIntAsync(SettingsService.BackupKeepDays, 30));
                return true;
            });
        }

        var export = sp.GetRequiredService<DriveExportService>();
        if (await settings.GetBoolAsync(SettingsService.DriveDaily))
            await notify.RunOnceAsync("drive-daily", today, async () =>
                (await export.ExportAsync("all", "Daily export / នាំចេញប្រចាំថ្ងៃ", DateTime.Today.AddDays(-1), DateTime.Today)).ok);

        if (await settings.GetBoolAsync(SettingsService.DriveMonthly) && DateTime.Today.Day == 1)
        {
            var start = DateTime.Today.AddMonths(-1);
            await notify.RunOnceAsync("drive-monthly", start.ToString("yyyyMM"), async () =>
                (await export.ExportAsync("all", $"Monthly report {start:MM/yyyy} / របាយការណ៍ប្រចាំខែ", start, DateTime.Today.AddDays(-1))).ok);
        }
    }
}
