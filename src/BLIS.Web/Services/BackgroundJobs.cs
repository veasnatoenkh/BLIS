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
public class NotificationService(IDbContextFactory<AppDbContext> factory, TelegramService telegram, SettingsService settings)
{
    public async Task NewApplicationAsync(EnrollmentApplication a)
    {
        if (!await settings.GetBoolAsync(SettingsService.TelegramNotifyEnrollment, true)) return;
        await telegram.SendMessageAsync(
            $"📝 <b>ពាក្យចុះឈ្មោះថ្មី / New application</b>\n👤 {TelegramService.Esc(a.NameKh)} {TelegramService.Esc(a.LastName + " " + a.FirstName)}\n📞 {TelegramService.Esc(a.Phone)} / {TelegramService.Esc(a.ParentPhone)}\n🕒 {a.AppliedAt:dd/MM/yyyy HH:mm}");
    }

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
        var (ok, _) = await telegram.SendMessageAsync($"⚠️ <b>សិស្សអវត្តមានញឹកញាប់ (៧ ថ្ងៃចុងក្រោយ)</b>\n<b>Repeated absences (last 7 days)</b>\n\n{string.Join("\n", lines)}");
        if (ok) await db.SaveChangesAsync();
    }

    /// <summary>Fees due within N days (or overdue) with a remaining balance; sent once per day.</summary>
    public async Task FeeRemindersAsync()
    {
        if (!await settings.GetBoolAsync(SettingsService.TelegramNotifyFees, true)) return;
        var days = await settings.GetIntAsync(SettingsService.FeeReminderDays, 3);
        await using var db = await factory.CreateDbContextAsync();
        var key = DateTime.Today.ToString("yyyyMMdd");
        if (await AlreadySent(db, "fees", key)) return;
        var limit = DateTime.Today.AddDays(days);
        var fees = await db.Fees.Include(f => f.Student).Include(f => f.Payments).Where(f => f.DueDate <= limit).ToListAsync();
        var due = fees.Where(f => f.Balance > 0).OrderBy(f => f.DueDate).ToList();
        if (due.Count == 0) return;
        var lines = due.Take(40).Select(f =>
            $"• {TelegramService.Esc(f.Student?.Display)} — {TelegramService.Esc(f.Description)}: <b>${f.Balance:#,##0.00}</b> ({(f.DueDate < DateTime.Today ? "ហួសកំណត់" : "ផុតកំណត់")} {f.DueDate:dd/MM})");
        var more = due.Count > 40 ? $"\n… +{due.Count - 40}" : "";
        var (ok, _) = await telegram.SendMessageAsync($"💰 <b>រំលឹកថ្លៃសិក្សា / Fee reminders</b>\nសរុប: ${due.Sum(f => f.Balance):#,##0.00}\n\n{string.Join("\n", lines)}{more}");
        if (ok)
        {
            db.NotificationLogs.Add(new NotificationLog { Kind = "fees", RefKey = key });
            await db.SaveChangesAsync();
        }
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

        var today = DateTime.Today.ToString("yyyyMMdd");
        await notify.FeeRemindersAsync();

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
