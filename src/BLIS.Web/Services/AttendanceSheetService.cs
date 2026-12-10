using BLIS.Web.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Services;

/// <summary>
/// Monthly paper attendance sheets (same layout as the school's "Attendent list.xlsx"):
/// download per class / program time slot, print, mark C/A/P by hand, then upload back.
/// Column AL (hidden) keeps the student code and AL1 the sheet target, so the upload knows what to record.
/// </summary>
public class AttendanceSheetService(IDbContextFactory<AppDbContext> factory, SettingsService settings)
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
                var students = await db.CourseEnrollments.Where(e => e.CourseId == c.Id && e.Status == EnrollmentStatus.Active)
                    .Select(e => e.Student!).Where(s => s.Status == StudentStatus.Active).OrderBy(s => s.StudentCode).AsNoTracking().ToListAsync();
                var name = string.IsNullOrWhiteSpace(c.NameKh) ? c.Name : c.NameKh;
                var slots = Split(c.TimeSlots);
                if (slots.Count <= 1) { groups.Add(new Group(name, $"{name} {c.TimeSlots}".Trim(), $"course:{c.Id}", null, c.Id, students)); continue; }
                var used = new HashSet<int>();
                foreach (var slot in slots)
                {
                    var inSlot = students.Where(s => (s.StudyTime ?? "").Contains(slot)).ToList();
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

        var schoolKh = await settings.GetAsync(SettingsService.SchoolNameKh, "");
        using var wb = new XLWorkbook();
        var names = new HashSet<string>();
        foreach (var g in groups) Write(wb, g, month, schoolKh, recs, names);
        if (groups.Count == 0) wb.Worksheets.Add("Empty").Cell(1, 1).Value = "No students";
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
        AttendanceStatus.Present => "C", AttendanceStatus.Absent => "A", AttendanceStatus.Permission => "P", _ => "L"
    };

    private static void Write(XLWorkbook wb, Group g, DateTime month, string schoolKh, List<AttendanceRecord> recs, HashSet<string> names)
    {
        var ws = wb.Worksheets.Add(SafeName(g.SheetName, names));
        var days = DateTime.DaysInMonth(month.Year, month.Month);
        int rows = Math.Max(g.Students.Count, 20);
        int last = FirstRow + rows - 1;
        string ColL(int c) => XLHelper.GetColumnLetterFromNumber(c);

        ws.Style.Font.FontName = Font;
        ws.Style.Font.FontSize = 12;
        ws.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;

        // Row 1 title
        var title = ws.Range(1, 1, 1, TotalCol + 2).Merge();
        title.Value = (string.IsNullOrWhiteSpace(schoolKh) ? "" : schoolKh + "  ·  ") + $"តារាងសម្រង់អវត្តមានប្រចាំខែ  ·  {g.Title}";
        title.Style.Font.Bold = true; title.Style.Font.FontSize = 14;
        title.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Row(1).Height = 31.5;

        // Header rows 2-4
        ws.Range("A2:A4").Merge().Value = "ល.រ";
        ws.Range("B2:B4").Merge().Value = "ឈ្មោះ";
        ws.Range("C2:C4").Merge().Value = "ភេទ";
        ws.Range("D2:E2").Merge().Value = "ប្រចាំខែ";
        var m = ws.Range(2, 6, 2, TotalCol + 2).Merge();
        m.FirstCell().Value = $"ខែ{KhMonths[month.Month - 1]} ឆ្នាំ{month.Year}  /  {month:MMMM yyyy}";
        m.Style.Font.Bold = true;

        for (int d = 1; d <= 31; d++)
        {
            int col = FirstDayCol + d - 1;
            ws.Column(col).Width = 4.2;
            if (d > days) { ws.Range(3, col, last, col).Style.Fill.BackgroundColor = XLColor.FromHtml("#BFBFBF"); continue; }
            var date = new DateTime(month.Year, month.Month, d);
            ws.Cell(3, col).Value = KhDays[(int)date.DayOfWeek];
            ws.Cell(4, col).Value = d;
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                ws.Range(3, col, 4, col).Style.Fill.BackgroundColor = XLColor.FromHtml("#FCE4D6");
        }
        ws.Range(3, FirstDayCol, 3, FirstDayCol + 30).Style.Alignment.TextRotation = 90;
        ws.Range(3, TotalCol, 3, TotalCol + 2).Merge().Value = "សរុប";
        ws.Cell(4, TotalCol).Value = "វត្តមាន";
        ws.Cell(4, TotalCol + 1).Value = "អវត្តមាន";
        ws.Cell(4, TotalCol + 2).Value = "ច្បាប់";
        ws.Row(3).Height = 79.5; ws.Row(4).Height = 37.5;
        var head = ws.Range(2, 1, 4, TotalCol + 2);
        head.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        head.Style.Alignment.WrapText = true;
        ws.Range(2, 1, 2, TotalCol + 2).Style.Fill.BackgroundColor = XLColor.FromHtml("#DDEBF7");

        // Students
        var byStudent = recs.Where(r => g.ClassId != null ? r.ClassId == g.ClassId && r.CourseId == null : r.CourseId == g.CourseId)
            .GroupBy(r => r.StudentId).ToDictionary(x => x.Key, x => x.ToList());
        for (int i = 0; i < rows; i++)
        {
            int r = FirstRow + i;
            ws.Cell(r, 1).Value = i + 1;
            if (i < g.Students.Count)
            {
                var s = g.Students[i];
                ws.Cell(r, 2).Value = string.IsNullOrWhiteSpace(s.NameKh) ? s.FullName : s.NameKh;
                ws.Cell(r, 3).Value = s.Gender == Gender.Female ? "ស្រី" : "ប្រុស";
                ws.Cell(r, CodeCol).Value = s.StudentCode;
                if (byStudent.TryGetValue(s.Id, out var list))
                    foreach (var a in list) ws.Cell(r, FirstDayCol + a.Date.Day - 1).Value = Mark(a.Status);
            }
            string range = $"{ColL(FirstDayCol)}{r}:{ColL(FirstDayCol + 30)}{r}";
            ws.Cell(r, TotalCol).FormulaA1 = $"COUNTIF({range},\"C\")+COUNTIF({range},\"L\")";
            ws.Cell(r, TotalCol + 1).FormulaA1 = $"COUNTIF({range},\"A\")";
            ws.Cell(r, TotalCol + 2).FormulaA1 = $"COUNTIF({range},\"P\")";
        }
        var body = ws.Range(2, 1, last, TotalCol + 2);
        body.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        body.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        ws.Range(FirstRow, 1, last, 1).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Range(FirstRow, 3, last, TotalCol + 2).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        ws.Range(FirstRow, FirstDayCol, last, FirstDayCol + days - 1).CreateDataValidation().List("\"C,A,P,L\"", true);

        // Legend + signature
        int lg = last + 2;
        ws.Range(lg, 1, lg, 20).Merge().Value = "C = មករៀន (វត្តមាន)    A = អវត្តមាន    P = ច្បាប់    L = មកយឺត";
        ws.Range(lg, 24, lg, TotalCol + 2).Merge().Value = "ហត្ថលេខាគ្រូ ......................................";

        // Hidden technical column: target + student codes (do not delete)
        ws.Cell(1, CodeCol).Value = "BLIS:" + g.Target + ":" + month.ToString("yyyy-MM");
        ws.Cell(4, CodeCol).Value = "ID";
        ws.Column(CodeCol).Hide();

        ws.Column(1).Width = 4.5; ws.Column(2).Width = 30.25; ws.Column(3).Width = 7.1;
        ws.Column(TotalCol).Width = 9; ws.Column(TotalCol + 1).Width = 9; ws.Column(TotalCol + 2).Width = 7.5;
        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape;
        ws.PageSetup.PaperSize = XLPaperSize.A4Paper;
        ws.PageSetup.FitToPages(1, 0);
        ws.PageSetup.Margins.Left = ws.PageSetup.Margins.Right = 0.25;
        ws.PageSetup.Margins.Top = ws.PageSetup.Margins.Bottom = 0.4;
        ws.PageSetup.PrintAreas.Add(1, 1, lg, TotalCol + 2);
        ws.PageSetup.SetRowsToRepeatAtTop(2, 4);
        ws.SheetView.FreezeRows(4);
        ws.SheetView.FreezeColumns(3);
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
