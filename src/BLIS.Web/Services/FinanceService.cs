using BLIS.Web.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Services;

public record FinanceMonth(int Month, decimal Tuition, decimal OtherIncome, decimal Salaries, decimal OtherExpense)
{
    public decimal Income => Tuition + OtherIncome;
    public decimal Expense => Salaries + OtherExpense;
    public decimal Net => Income - Expense;
}

/// <summary>Monthly / yearly income and expense totals (tuition payments + other income, salaries + other expenses).</summary>
public class FinanceService(IDbContextFactory<AppDbContext> factory)
{
    public static readonly string[] KhMonths = AttendanceSheetService.KhMonths;

    public async Task<List<FinanceMonth>> YearAsync(int year)
    {
        var from = new DateTime(year, 1, 1); var to = from.AddYears(1);
        await using var db = await factory.CreateDbContextAsync();
        var pay = await db.Payments.Where(p => p.PaidAt >= from && p.PaidAt < to).Select(p => new { p.PaidAt, p.Amount }).ToListAsync();
        var sal = await db.SalaryPayments.Where(p => p.PaidAt >= from && p.PaidAt < to).Select(p => new { p.PaidAt, p.Total }).ToListAsync();
        var tx = await db.Transactions.Where(t => t.Date >= from && t.Date < to).Select(t => new { t.Date, t.Type, t.Amount }).ToListAsync();
        return Enumerable.Range(1, 12).Select(m => new FinanceMonth(m,
            pay.Where(p => p.PaidAt.Month == m).Sum(p => p.Amount),
            tx.Where(t => t.Date.Month == m && t.Type == TransactionType.Income).Sum(t => t.Amount),
            sal.Where(p => p.PaidAt.Month == m).Sum(p => p.Total),
            tx.Where(t => t.Date.Month == m && t.Type == TransactionType.Expense).Sum(t => t.Amount))).ToList();
    }

    /// <summary>Excel report for a period: summary by month, all income/expense lines, tuition payments, salaries.</summary>
    public async Task<byte[]> ExcelAsync(DateTime from, DateTime to)
    {
        var end = to.Date.AddDays(1);
        await using var db = await factory.CreateDbContextAsync();
        var pay = await db.Payments.Include(p => p.Fee).ThenInclude(f => f!.Student).Where(p => p.PaidAt >= from && p.PaidAt < end).AsNoTracking().OrderBy(p => p.PaidAt).ToListAsync();
        var sal = await db.SalaryPayments.Include(s => s.Teacher).Where(p => p.PaidAt >= from && p.PaidAt < end).AsNoTracking().OrderBy(p => p.PaidAt).ToListAsync();
        var tx = await db.Transactions.Where(t => t.Date >= from && t.Date < end).AsNoTracking().OrderBy(t => t.Date).ToListAsync();

        using var wb = new XLWorkbook();
        wb.Style.Font.FontName = "Khmer OS Siemreap";
        wb.Style.Font.FontSize = 11;

        // 1. Summary by month
        var ws = wb.Worksheets.Add("សរុបប្រចាំខែ");
        ws.Cell(1, 1).Value = $"របាយការណ៍ចំណូល-ចំណាយ  {from:dd/MM/yyyy} - {to:dd/MM/yyyy}";
        ws.Range(1, 1, 1, 8).Merge().Style.Font.SetBold().Font.SetFontSize(14);
        string[] h = { "ខែ / Month", "ថ្លៃសិក្សា / Tuition", "ចំណូលផ្សេងៗ / Other income", "ចំណូលសរុប / Total income", "ប្រាក់ខែគ្រូ / Salaries", "ចំណាយផ្សេងៗ / Other expenses", "ចំណាយសរុប / Total expenses", "សមតុល្យ / Net" };
        for (int i = 0; i < h.Length; i++) ws.Cell(3, i + 1).Value = h[i];
        var months = new List<DateTime>();
        for (var m = new DateTime(from.Year, from.Month, 1); m < end; m = m.AddMonths(1)) months.Add(m);
        int r = 4;
        foreach (var m in months)
        {
            var me = m.AddMonths(1);
            decimal tu = pay.Where(p => p.PaidAt >= m && p.PaidAt < me).Sum(p => p.Amount);
            decimal oi = tx.Where(t => t.Date >= m && t.Date < me && t.Type == TransactionType.Income).Sum(t => t.Amount);
            decimal sa = sal.Where(p => p.PaidAt >= m && p.PaidAt < me).Sum(p => p.Total);
            decimal oe = tx.Where(t => t.Date >= m && t.Date < me && t.Type == TransactionType.Expense).Sum(t => t.Amount);
            ws.Cell(r, 1).Value = $"{KhMonths[m.Month - 1]} {m.Year}";
            ws.Cell(r, 2).Value = tu; ws.Cell(r, 3).Value = oi; ws.Cell(r, 4).FormulaA1 = $"B{r}+C{r}";
            ws.Cell(r, 5).Value = sa; ws.Cell(r, 6).Value = oe; ws.Cell(r, 7).FormulaA1 = $"E{r}+F{r}"; ws.Cell(r, 8).FormulaA1 = $"D{r}-G{r}";
            r++;
        }
        ws.Cell(r, 1).Value = "សរុប / Total";
        for (int c = 2; c <= 8; c++) ws.Cell(r, c).FormulaA1 = $"SUM({XLHelper.GetColumnLetterFromNumber(c)}4:{XLHelper.GetColumnLetterFromNumber(c)}{r - 1})";
        ws.Range(r, 1, r, 8).Style.Font.Bold = true;
        ws.Range(r, 1, r, 8).Style.Fill.BackgroundColor = XLColor.FromHtml("#FFF2CC");
        Style(ws, 3, r, 8);
        ws.Range(4, 2, r, 8).Style.NumberFormat.Format = "$#,##0.00";
        ws.Range(4, 8, r, 8).AddConditionalFormat().WhenLessThan(0).Font.SetFontColor(XLColor.Red);

        // 2. Lines
        var w2 = wb.Worksheets.Add("ចំណូល-ចំណាយ");
        string[] h2 = { "កាលបរិច្ឆេទ / Date", "ប្រភេទ / Type", "ប្រភេទរង / Category", "ចំនួន / Amount", "ពិពណ៌នា / Description", "លេខយោង / Reference" };
        for (int i = 0; i < h2.Length; i++) w2.Cell(1, i + 1).Value = h2[i];
        r = 2;
        foreach (var t in tx)
        {
            w2.Cell(r, 1).Value = t.Date; w2.Cell(r, 2).Value = t.Type == TransactionType.Income ? "ចំណូល" : "ចំណាយ";
            w2.Cell(r, 3).Value = t.Category; w2.Cell(r, 4).Value = t.Type == TransactionType.Income ? t.Amount : -t.Amount;
            w2.Cell(r, 5).Value = t.Description; w2.Cell(r, 6).Value = t.Reference; r++;
        }
        Style(w2, 1, r - 1, 6);
        w2.Column(1).Style.DateFormat.Format = "dd/MM/yyyy"; w2.Column(4).Style.NumberFormat.Format = "$#,##0.00";

        // 3. Tuition payments
        var w3 = wb.Worksheets.Add("ថ្លៃសិក្សា");
        string[] h3 = { "កាលបរិច្ឆេទ / Date", "លេខបង្កាន់ដៃ / Receipt", "អត្តលេខ / ID", "សិស្ស / Student", "បង់សម្រាប់ / For", "ចំនួន / Amount", "វិធីបង់ / Method", "អ្នកទទួល / Received by" };
        for (int i = 0; i < h3.Length; i++) w3.Cell(1, i + 1).Value = h3[i];
        r = 2;
        foreach (var p in pay)
        {
            w3.Cell(r, 1).Value = p.PaidAt; w3.Cell(r, 2).Value = p.ReceiptNo; w3.Cell(r, 3).Value = p.Fee?.Student?.StudentCode;
            w3.Cell(r, 4).Value = p.Fee?.Student?.Display; w3.Cell(r, 5).Value = p.Fee?.Description; w3.Cell(r, 6).Value = p.Amount;
            w3.Cell(r, 7).Value = p.Method.ToString(); w3.Cell(r, 8).Value = p.ReceivedBy; r++;
        }
        Style(w3, 1, r - 1, 8);
        w3.Column(1).Style.DateFormat.Format = "dd/MM/yyyy"; w3.Column(6).Style.NumberFormat.Format = "$#,##0.00";

        // 4. Salaries
        var w4 = wb.Worksheets.Add("ប្រាក់ខែគ្រូ");
        string[] h4 = { "ខែ / Month", "គ្រូ / Teacher", "ប្រាក់គោល / Base", "ម៉ោង / Hours", "តម្លៃ/ម៉ោង / Rate", "ប្រាក់រង្វាន់ / Bonus", "កាត់ / Deduction", "សរុប / Total", "ថ្ងៃបើក / Paid at" };
        for (int i = 0; i < h4.Length; i++) w4.Cell(1, i + 1).Value = h4[i];
        r = 2;
        foreach (var s in sal)
        {
            w4.Cell(r, 1).Value = s.Month; w4.Cell(r, 2).Value = s.Teacher?.Display; w4.Cell(r, 3).Value = s.BaseSalary; w4.Cell(r, 4).Value = s.Hours;
            w4.Cell(r, 5).Value = s.HourlyRate; w4.Cell(r, 6).Value = s.Bonus; w4.Cell(r, 7).Value = s.Deduction; w4.Cell(r, 8).Value = s.Total; w4.Cell(r, 9).Value = s.PaidAt; r++;
        }
        Style(w4, 1, r - 1, 9);
        w4.Range(2, 3, Math.Max(2, r - 1), 8).Style.NumberFormat.Format = "#,##0.00"; w4.Column(9).Style.DateFormat.Format = "dd/MM/yyyy";

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    private static void Style(IXLWorksheet ws, int headRow, int lastRow, int cols)
    {
        var head = ws.Range(headRow, 1, headRow, cols);
        head.Style.Font.Bold = true; head.Style.Font.FontColor = XLColor.White;
        head.Style.Fill.BackgroundColor = XLColor.FromHtml("#0B3B5C");
        head.Style.Alignment.WrapText = true;
        var all = ws.Range(headRow, 1, Math.Max(headRow, lastRow), cols);
        all.Style.Border.OutsideBorder = XLBorderStyleValues.Thin; all.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        ws.Columns(1, cols).Width = 18;
        ws.SheetView.FreezeRows(headRow);
        ws.PageSetup.PageOrientation = XLPageOrientation.Landscape; ws.PageSetup.FitToPages(1, 0);
    }
}
