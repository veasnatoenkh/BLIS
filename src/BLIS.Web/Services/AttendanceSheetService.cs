using BLIS.Web.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Services;

/// <summary>
/// Monthly paper attendance sheets (same layout as the school's "Attendent list.xlsx"):
/// download per class / program time slot, print, mark C/A/P by hand, then upload back.
/// Column AL (hidden) keeps the student code and AL1 the sheet target, so the upload knows what to record.
/// </summary>
public class AttendanceSheetService(IDbContextFactory<AppDbContext> factory)
{
    public const string Font = "Khmer OS Siemreap";
    private const int FirstRow = 5, FirstDayCol = 4, TotalCol = 35, CodeCol = 38; // D..AH = 31 days, AI..AK totals, AL code
    private static readonly string[] KhDays = { "អាទិត្យ", "ច័ន្ទ", "អង្គារ", "ពុធ", "ព្រហស្បតិ៍", "សុក្រ", "សៅរ៍" };
    public static readonly string[] KhMonths = { "មករា", "កុម្ភៈ", "មីនា", "មេសា", "ឧសភា", "មិថុនា", "កក្កដា", "សីហា", "កញ្ញា", "តុលា", "វិច្ឆិកា", "ធ្នូ" };

    private record Group(string SheetName, string Title, string Target, int? ClassId, int? CourseId, List<Student> Students);

    /// <param name="mode">"class", "course" or "all" (every active program, one sheet per time slot)</param>
    public async Task<byte[]> BuildAsync(string mode, int? id, DateTime month)
    {
        month = new DateTime(month.Year, month.Month, 1);
        await using var db = await factory.CreateDbContextAsync();
        var groups = new List<Group>();
        if (mode == "class" && id != null)
        {
            var c = await db.Classes.FindAsync(id) ?? throw new InvalidOperationException("Class not found");
            var students = await db.Students.Where(s => s.ClassId == id && s.Status == StudentStatus.Active).OrderBy(s => s.StudentCode).AsNoTracking().ToListAsync();
            groups.Add(new Group(c.Name, c.Name, $"class:{c.Id}", c.Id, null, students));
        }
        else
        {
            var courses = mode == "course" && id != null
                ? await db.Courses.Where(c => c.Id == id).AsNoTracking().ToListAsync()
                : await db.Courses.Where(c => c.IsActive).OrderBy(c => c.ProgramType).ThenBy(c => c.Name).AsNoTracking().ToListAsync();
            foreach (var c in courses)
            {
                var rows = await db.CourseEnrollments.Where(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Active && e.Student!.Status == StudentStatus.Active)
                    .Select(e => new { e.Student, e.StudyTime }).AsNoTracking().ToListAsync();
                rows = rows.GroupBy(r => r.Student!.Id).Select(g => g.First()).OrderBy(r => r.Student!.StudentCode).ToList();
                var students = rows.Select(r => r.Student!).ToList();
                // Each course keeps its own study time; older enrollments fall back to the student's single study time.
                var times = rows.ToDictionary(r => r.Student!.Id, r => string.IsNullOrWhiteSpace(r.StudyTime) ? r.Student!.StudyTime ?? "" : r.StudyTime);
                var name = string.IsNullOrWhiteSpace(c.NameKh) ? c.Name : c.NameKh;
                var slots = Split(c.AllSlots).Distinct().ToList();
                if (slots.Count <= 1) { groups.Add(new Group(name, $"{name} {c.TimeSlots}".Trim(), $"course:{c.Id}", null, c.Id, students)); continue; }
                var used = new HashSet<int>();
                foreach (var slot in slots)
                {
                    var inSlot = students.Where(s => times[s.Id].Contains(slot)).ToList();
                    used.UnionWith(inSlot.Select(s => s.Id));
                    groups.Add(new Group(Fit(name, ShortSlot(slot)), $"{name} · {L(slot)}", $"course:{c.Id}", null, c.Id, inSlot));
                }
                var rest = students.Where(s => !used.Contains(s.Id)).ToList();
                if (rest.Count > 0) groups.Add(new Group(Fit(name, "ផ្សេងៗ"), $"{name} · ម៉ោងផ្សេងៗ", $"course:{c.Id}", null, c.Id, rest));
            }
        }

        // Pre-fill marks already recorded in the system for this month
        var end = month.AddMonths(1);
        var recs = await db.Attendance.Where(a => a.Date >= month && a.Date < end).AsNoTracking().ToListAsync();

        // Start from the school's own template so the printed sheet looks exactly the same
        using var tpl = typeof(AttendanceSheetService).Assembly.GetManifestResourceStream("attendance-template.xlsx")!;
        using var wb = new XLWorkbook(tpl);
        var master = wb.Worksheets.First(w => w.Cell(2, 6).DataType == XLDataType.DateTime);
        var originals = wb.Worksheets.ToList();
        var names = new HashSet<string>();
        foreach (var g in groups) Write(master, g, month, recs, names);
        foreach (var w in originals) w.Delete();
        if (groups.Count == 0) wb.Worksheets.Add("Empty").Cell(1, 1).Value = "No students";
        wb.Worksheets.First().SetTabActive().Select();
        wb.CalculateMode = XLCalculateMode.Auto;
        wb.ForceFullCalculation = true;
        wb.FullCalculationOnLoad = true;
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static string L(string slot) => slot.Replace("-", " - ");
    public static List<string> Split(string? s) => (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();

    /// <summary>"16:00-17:00" → "4-5" like the school's sheet names (7-11, 1-4, 4-5 ...).</summary>
    private static string ShortSlot(string slot)
    {
        static string H(string t) => int.TryParse(t.Split(':')[0], out var h) ? (h > 12 ? h - 12 : h).ToString() : t;
        var p = slot.Split('-', StringSplitOptions.TrimEntries);
        return p.Length == 2 ? $"{H(p[0])}-{H(p[1])}" : slot;
    }

    /// <summary>Sheet names are max 31 chars: shorten the program name, keep the time.</summary>
    private static string Fit(string name, string suffix)
    {
        int max = 27 - suffix.Length;
        return (name.Length > max ? name[..max].TrimEnd() : name) + " " + suffix;
    }

    private static string SafeName(string name, HashSet<string> used)
    {
        foreach (var ch in new[] { '[', ']', ':', '*', '?', '/', '\\' }) name = name.Replace(ch, ' ');
        name = name.Trim();
        if (name.Length > 28) name = name[..28];
        var n = name; var i = 2;
        while (!used.Add(n.ToLowerInvariant())) n = $"{name} {i++}";
        return n;
    }

    private static string Mark(AttendanceStatus s) => s switch
    {
        AttendanceStatus.Present => "C", AttendanceStatus.Absent => "A", AttendanceStatus.Permission => "P", _ => "C"
    };

    private const int TemplateRows = 23; // template has student rows 5..27

    private static void Write(IXLWorksheet master, Group g, DateTime month, List<AttendanceRecord> recs, HashSet<string> names)
    {
        var ws = master.CopyTo(SafeName(g.SheetName, names));
        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
        ws.PageSetup.Scale = 57;
        ws.SheetView.View = XLSheetViewOptions.PageBreakPreview;
        ws.SheetView.ZoomScale = 85;
        int rows = Math.Max(g.Students.Count, TemplateRows);
        if (rows > TemplateRows) ws.Row(FirstRow + 1).InsertRowsBelow(rows - TemplateRows); // copies the row formatting
        int last = FirstRow + rows - 1;
        string ColL(int c) => XLHelper.GetColumnLetterFromNumber(c);

        // Month (the day grid and weekday names are formulas in the template)
        ws.Cell(2, 6).Value = month;
        ws.Cell(2, 39).Value = new DateTime(month.Year, 1, 1); // AM2: start of the month drop-down list

        // Clear the sample marks, then fill students
        ws.Range(FirstRow, 2, last, FirstDayCol + 30).Clear(XLClearOptions.Contents);
        var byStudent = recs.Where(r => g.ClassId != null ? r.ClassId == g.ClassId && r.CourseId == null : r.CourseId == g.CourseId)
            .GroupBy(r => r.StudentId).ToDictionary(x => x.Key, x => x.ToList());
        for (int i = 0; i < rows; i++)
        {
            int r = FirstRow + i;
            if (i < g.Students.Count)
            {
                ws.Cell(r, 1).Value = i + 1;
                var s = g.Students[i];
                ws.Cell(r, 2).Value = string.IsNullOrWhiteSpace(s.NameKh) ? s.FullName : s.NameKh;
                ws.Cell(r, 3).Value = s.Gender == Gender.Female ? "ស្រី" : "ប្រុស";
                ws.Cell(r, CodeCol).Value = s.StudentCode;
                if (byStudent.TryGetValue(s.Id, out var list))
                    foreach (var a in list) ws.Cell(r, FirstDayCol + a.Date.Day - 1).Value = Mark(a.Status);
            }
            else ws.Cell(r, 1).Value = i < TemplateRows - 1 ? i + 1 : Blank.Value;
            string range = $"{ColL(FirstDayCol)}{r}:{ColL(FirstDayCol + 30)}{r}";
            ws.Cell(r, TotalCol).FormulaA1 = $"COUNTIF({range},\"C\")";
            ws.Cell(r, TotalCol + 1).FormulaA1 = $"COUNTIF({range},\"A\")";
            ws.Cell(r, TotalCol + 2).FormulaA1 = $"COUNTIF({range},\"P\")";
        }
        if (rows > TemplateRows)
        {
            ws.PageSetup.PrintAreas.Clear();
            ws.PageSetup.PrintAreas.Add(1, 1, last, TotalCol + 2);
        }

        // Hidden technical column AL: target + student codes (do not delete)
        ws.Cell(1, CodeCol).Value = "BLIS:" + g.Target + ":" + month.ToString("yyyy-MM");
        ws.Cell(4, CodeCol).Value = "ID";
        ws.Column(CodeCol).Hide();
    }

    public record ImportResult(int Saved, int Sheets, List<string> Errors);

    private static AttendanceStatus? Parse(string v)
    {
        v = v.Trim().ToUpperInvariant();
        if (v.Length == 0) return null;
        return v switch
        {
            "C" or "✓" or "√" or "X" or "1" or "ម" or "វ" or "PR" => AttendanceStatus.Present,
            "A" or "0" or "អ" => AttendanceStatus.Absent,
            "P" or "ច" => AttendanceStatus.Permission,
            "L" or "យ" => AttendanceStatus.Late,
            _ => (AttendanceStatus?)(AttendanceStatus)(-1)
        };
    }

    /// <summary>Reads a filled sheet and creates/updates attendance records.</summary>
    /// <param name="allowedClassIds">null = admin (any); otherwise the class ids the teacher may record</param>
    public async Task<ImportResult> ImportAsync(Stream stream, string recordedBy, HashSet<int>? allowedClassIds, HashSet<int>? allowedCourseIds)
    {
        var errors = new List<string>();
        int saved = 0, sheets = 0;
        using var wb = new XLWorkbook(stream);
        await using var db = await factory.CreateDbContextAsync();
        var codes = await db.Students.Select(s => new { s.Id, s.StudentCode, s.ClassId }).ToListAsync();
        var byCode = codes.ToDictionary(s => s.StudentCode.Trim().ToUpperInvariant(), s => s);
        foreach (var ws in wb.Worksheets)
        {
            var meta = ws.Cell(1, CodeCol).GetString();
            if (!meta.StartsWith("BLIS:")) continue;
            var parts = meta.Split(':');
            if (parts.Length < 3 || !int.TryParse(parts[2], out var targetId)) { errors.Add($"{ws.Name}: invalid sheet"); continue; }
            bool isClass = parts[1] == "class";
            if (isClass ? allowedClassIds != null && !allowedClassIds.Contains(targetId) : allowedCourseIds != null && !allowedCourseIds.Contains(targetId))
            { errors.Add($"{ws.Name}: not allowed"); continue; }

            // Month: F2 if it holds a real date (old/hand-made sheets), otherwise the hidden meta
            DateTime month;
            var f2 = ws.Cell(2, 6);
            if (f2.DataType == XLDataType.DateTime) month = f2.GetDateTime();
            else if (f2.DataType == XLDataType.Number) month = DateTime.FromOADate(f2.GetDouble());
            else if (parts.Length >= 4 && DateTime.TryParse(parts[3] + "-01", out var mm)) month = mm;
            else { errors.Add($"{ws.Name}: month not found"); continue; }
            month = new DateTime(month.Year, month.Month, 1);
            int days = DateTime.DaysInMonth(month.Year, month.Month);
            sheets++;

            var end = month.AddMonths(1);
            var q = db.Attendance.Where(a => a.Date >= month && a.Date < end);
            q = isClass ? q.Where(a => a.ClassId == targetId && a.CourseId == null) : q.Where(a => a.CourseId == targetId);
            var existing = await q.ToListAsync();

            int lastRow = ws.LastRowUsed()?.RowNumber() ?? 0;
            for (int r = FirstRow; r <= lastRow; r++)
            {
                var code = ws.Cell(r, CodeCol).GetString().Trim().ToUpperInvariant();
                if (code.Length == 0) continue;
                if (!byCode.TryGetValue(code, out var st)) { errors.Add($"{ws.Name} R{r}: {code} ?"); continue; }
                for (int d = 1; d <= days; d++)
                {
                    var cell = ws.Cell(r, FirstDayCol + d - 1);
                    var status = Parse(cell.GetFormattedString());
                    if (status == null) continue;
                    if ((int)status.Value < 0) { errors.Add($"{ws.Name} {cell.Address}: \"{cell.GetString()}\""); continue; }
                    var date = new DateTime(month.Year, month.Month, d);
                    if (date > DateTime.Today) continue;
                    var e = existing.FirstOrDefault(x => x.StudentId == st.Id && x.Date == date);
                    if (e == null)
                    {
                        e = new AttendanceRecord
                        {
                            StudentId = st.Id, Date = date, Status = status.Value, RecordedBy = recordedBy, Note = "Excel",
                            ClassId = isClass ? targetId : st.ClassId, CourseId = isClass ? null : targetId
                        };
                        db.Attendance.Add(e); existing.Add(e); saved++;
                    }
                    else if (e.Status != status.Value) { e.Status = status.Value; e.RecordedBy = recordedBy; saved++; }
                }
            }
        }
        await db.SaveChangesAsync();
        return new ImportResult(saved, sheets, errors);
    }
}
