using BLIS.Web.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Services;

public class ExcelService(IDbContextFactory<AppDbContext> factory, NumberService numbers)
{
    public const string Mime = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    private static IXLWorksheet Sheet(XLWorkbook wb, string name, string[] headers, IEnumerable<object?[]> rows)
    {
        var ws = wb.Worksheets.Add(name);
        for (int i = 0; i < headers.Length; i++) ws.Cell(1, i + 1).Value = headers[i];
        var header = ws.Range(1, 1, 1, headers.Length);
        header.Style.Font.Bold = true;
        header.Style.Fill.BackgroundColor = XLColor.FromHtml("#1E3A8A");
        header.Style.Font.FontColor = XLColor.White;
        int r = 2;
        foreach (var row in rows)
        {
            for (int c = 0; c < row.Length; c++)
            {
                var v = row[c];
                var cell = ws.Cell(r, c + 1);
                switch (v)
                {
                    case null: break;
                    case DateTime d: cell.Value = d; cell.Style.DateFormat.Format = "dd/MM/yyyy"; break;
                    case decimal m: cell.Value = m; cell.Style.NumberFormat.Format = "#,##0.00"; break;
                    case int n: cell.Value = n; break;
                    case double db: cell.Value = db; break;
                    default: cell.Value = v.ToString(); break;
                }
            }
            r++;
        }
        ws.SheetView.FreezeRows(1);
        if (r > 2) ws.Range(1, 1, r - 1, headers.Length).SetAutoFilter();
        ws.Columns().AdjustToContents(1, Math.Min(r, 200), 8, 60);
        return ws;
    }

    private static byte[] ToBytes(XLWorkbook wb)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static async Task AddStudents(AppDbContext db, XLWorkbook wb)
    {
        var list = await db.Students.Include(s => s.Class).AsNoTracking().OrderBy(s => s.StudentCode).ToListAsync();
        Sheet(wb, "Students", new[] { "Code", "Last name", "First name", "Khmer name", "Gender", "Date of birth", "Class", "Phone", "Parent", "Parent phone", "Address", "Status", "Enrolled" },
            list.Select(s => new object?[] { s.StudentCode, s.LastName, s.FirstName, s.NameKh, s.Gender.ToString(), s.DateOfBirth, s.Class?.Name, s.Phone, s.ParentName, s.ParentPhone, s.Address, s.Status.ToString(), s.EnrolledDate }));
    }

    private static async Task AddTeachers(AppDbContext db, XLWorkbook wb)
    {
        var list = await db.Teachers.AsNoTracking().OrderBy(s => s.FullName).ToListAsync();
        Sheet(wb, "Teachers", new[] { "Code", "Name", "Khmer name", "Gender", "Phone", "Email", "Base salary", "Hourly rate", "Hire date", "Active" },
            list.Select(t => new object?[] { t.Code, t.FullName, t.FullNameKh, t.Gender.ToString(), t.Phone, t.Email, t.BaseSalary, t.HourlyRate, t.HireDate, t.IsActive ? "Yes" : "No" }));
    }

    private static async Task AddAttendance(AppDbContext db, XLWorkbook wb, DateTime from, DateTime to, int? classId)
    {
        var q = db.Attendance.Include(a => a.Student).Include(a => a.Class).Include(a => a.Course).AsNoTracking()
            .Where(a => a.Date >= from && a.Date <= to);
        if (classId != null) q = q.Where(a => a.ClassId == classId);
        var list = await q.OrderBy(a => a.Date).ThenBy(a => a.Student!.StudentCode).ToListAsync();
        Sheet(wb, "Attendance", new[] { "Date", "Code", "Student", "Class / Course", "Status", "Note", "Recorded by" },
            list.Select(a => new object?[] { a.Date, a.Student?.StudentCode, a.Student?.Display, a.Class?.Name ?? a.Course?.Name, a.Status.ToString(), a.Note, a.RecordedBy }));

        var summary = list.GroupBy(a => a.Student!).Select(g => new object?[]
        {
            g.Key.StudentCode, g.Key.Display, g.Count(x => x.Status == AttendanceStatus.Present), g.Count(x => x.Status == AttendanceStatus.Absent),
            g.Count(x => x.Status == AttendanceStatus.Permission), g.Count(x => x.Status == AttendanceStatus.Late),
            g.Any() ? Math.Round(100.0 * g.Count(x => x.Status is AttendanceStatus.Present or AttendanceStatus.Late) / g.Count(), 1) : 0.0
        });
        Sheet(wb, "Attendance summary", new[] { "Code", "Student", "Present", "Absent", "Permission", "Late", "Rate %" }, summary);
    }

    private static async Task AddFees(AppDbContext db, XLWorkbook wb)
    {
        var fees = await db.Fees.Include(f => f.Student).Include(f => f.Payments).AsNoTracking().OrderBy(f => f.DueDate).ToListAsync();
        Sheet(wb, "Fees", new[] { "Code", "Student", "Description", "Amount", "Discount", "Paid", "Balance", "Due date" },
            fees.Select(f => new object?[] { f.Student?.StudentCode, f.Student?.Display, f.Description, f.Amount, f.Discount, f.Paid, f.Balance, f.DueDate }));
        var pays = await db.Payments.Include(p => p.Fee).ThenInclude(f => f!.Student).AsNoTracking().OrderBy(p => p.PaidAt).ToListAsync();
        Sheet(wb, "Payments", new[] { "Receipt", "Date", "Code", "Student", "For", "Amount", "Method", "Received by" },
            pays.Select(p => new object?[] { p.ReceiptNo, p.PaidAt, p.Fee?.Student?.StudentCode, p.Fee?.Student?.Display, p.Fee?.Description, p.Amount, p.Method.ToString(), p.ReceivedBy }));
    }

    private static async Task AddGrades(AppDbContext db, XLWorkbook wb)
    {
        var grades = await db.Grades.Include(g => g.Student).Include(g => g.Exam).ThenInclude(e => e!.Subject)
            .Include(g => g.Exam).ThenInclude(e => e!.Class).AsNoTracking().ToListAsync();
        Sheet(wb, "Grades", new[] { "Exam", "Date", "Class", "Subject", "Code", "Student", "Score", "Max", "Remark" },
            grades.OrderBy(g => g.Exam!.Date).Select(g => new object?[] { g.Exam?.Name, g.Exam?.Date, g.Exam?.Class?.Name, g.Exam?.Subject?.Name, g.Student?.StudentCode, g.Student?.Display, g.Score, g.Exam?.MaxScore, g.Remark }));
    }

    private static async Task AddFinance(AppDbContext db, XLWorkbook wb)
    {
        var tx = await db.Transactions.AsNoTracking().OrderBy(t => t.Date).ToListAsync();
        Sheet(wb, "Income & Expenses", new[] { "Date", "Type", "Category", "Amount", "Description", "Reference" },
            tx.Select(t => new object?[] { t.Date, t.Type.ToString(), t.Category, t.Amount, t.Description, t.Reference }));
        var sal = await db.SalaryPayments.Include(s => s.Teacher).AsNoTracking().OrderBy(s => s.Month).ToListAsync();
        Sheet(wb, "Salaries", new[] { "Month", "Teacher", "Base", "Hours", "Rate", "Bonus", "Deduction", "Total", "Paid at" },
            sal.Select(s => new object?[] { s.Month, s.Teacher?.Display, s.BaseSalary, s.Hours, s.HourlyRate, s.Bonus, s.Deduction, s.Total, s.PaidAt }));
    }

    public async Task<byte[]> ExportAsync(string kind, DateTime? from = null, DateTime? to = null, int? classId = null)
    {
        await using var db = await factory.CreateDbContextAsync();
        using var wb = new XLWorkbook();
        var f = from ?? DateTime.Today.AddMonths(-1);
        var t = to ?? DateTime.Today;
        switch (kind)
        {
            case "students": await AddStudents(db, wb); break;
            case "teachers": await AddTeachers(db, wb); break;
            case "attendance": await AddAttendance(db, wb, f, t, classId); break;
            case "fees": await AddFees(db, wb); break;
            case "grades": await AddGrades(db, wb); break;
            case "finance": await AddFinance(db, wb); break;
            default:
                await AddStudents(db, wb); await AddTeachers(db, wb); await AddAttendance(db, wb, f, t, null);
                await AddFees(db, wb); await AddGrades(db, wb); await AddFinance(db, wb);
                break;
        }
        return ToBytes(wb);
    }

    public byte[] StudentImportTemplate()
    {
        using var wb = new XLWorkbook();
        Sheet(wb, "Students", new[] { "Last name", "First name", "Khmer name", "Gender (M/F)", "Date of birth (dd/MM/yyyy)", "Class", "Phone", "Parent", "Parent phone", "Address" },
            new[] { new object?[] { "Sok", "Dara", "សុខ ដារា", "M", "15/03/2012", "Grade 7A", "012345678", "Sok Chan", "098765432", "Phnom Penh" } });
        return ToBytes(wb);
    }

    /// <summary>Imports students from the first sheet. Returns (imported, errors).</summary>
    public async Task<(int imported, List<string> errors)> ImportStudentsAsync(Stream stream)
    {
        var errors = new List<string>();
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        ms.Position = 0;
        using var wb = new XLWorkbook(ms);
        var ws = wb.Worksheets.First();
        await using var db = await factory.CreateDbContextAsync();
        var classes = await db.Classes.ToListAsync();
        var next = await numbers.NextStudentCodeAsync();
        var prefix = next[..4];
        var seq = int.Parse(next[4..]);
        int count = 0;
        foreach (var row in ws.RowsUsed().Skip(1))
        {
            var last = row.Cell(1).GetString().Trim();
            var first = row.Cell(2).GetString().Trim();
            if (string.IsNullOrEmpty(last) && string.IsNullOrEmpty(first)) continue;
            if (string.IsNullOrEmpty(first)) { errors.Add($"Row {row.RowNumber()}: first name is required"); continue; }
            DateTime? dob = null;
            var dobCell = row.Cell(5);
            if (dobCell.DataType == XLDataType.DateTime) dob = dobCell.GetDateTime();
            else if (DateTime.TryParseExact(dobCell.GetString().Trim(), new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" }, null, System.Globalization.DateTimeStyles.None, out var d)) dob = d;
            var className = row.Cell(6).GetString().Trim();
            var cls = classes.FirstOrDefault(c => c.Name.Equals(className, StringComparison.OrdinalIgnoreCase));
            if (cls == null && !string.IsNullOrEmpty(className))
            {
                cls = new SchoolClass { Name = className };
                db.Classes.Add(cls);
                classes.Add(cls);
            }
            var g = row.Cell(4).GetString().Trim().ToUpperInvariant();
            db.Students.Add(new Student
            {
                StudentCode = $"{prefix}{seq++:0000}",
                LastName = last, FirstName = first, NameKh = row.Cell(3).GetString().Trim(),
                Gender = g.StartsWith("F") || g.Contains("ស្រី") ? Gender.Female : Gender.Male,
                DateOfBirth = dob, Class = cls,
                Phone = row.Cell(7).GetString().Trim(), ParentName = row.Cell(8).GetString().Trim(),
                ParentPhone = row.Cell(9).GetString().Trim(), Address = row.Cell(10).GetString().Trim()
            });
            count++;
        }
        await db.SaveChangesAsync();
        return (count, errors);
    }
}
