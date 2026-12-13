using BLIS.Web.Data;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Services;

public enum RankPeriod { Month, Semester, Year }

public record RankRow(int Rank, Student Student, decimal Average, int ExamCount);

public record RankResult(string ClassName, string PeriodKh, string PeriodEn, List<RankRow> Rows);

/// <summary>
/// Ranks students of a class by their average exam percentage over a month, semester or academic year.
/// Ties share the same rank (1, 2, 2, 4 ...).
/// </summary>
public class RankingService(IDbContextFactory<AppDbContext> factory)
{
    private static readonly string[] KhMonths = { "មករា", "កុម្ភៈ", "មីនា", "មេសា", "ឧសភា", "មិថុនា", "កក្កដា", "សីហា", "កញ្ញា", "តុលា", "វិច្ឆិកា", "ធ្នូ" };

    /// <param name="value">Month: "yyyy-MM"; Semester: semester id; Year: academic year id.</param>
    public async Task<RankResult?> RankAsync(int classId, RankPeriod period, string value)
    {
        await using var db = await factory.CreateDbContextAsync();
        var cls = await db.Classes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == classId);
        if (cls == null) return null;

        var exams = db.Exams.Where(e => e.ClassId == classId);
        string kh, en;
        switch (period)
        {
            case RankPeriod.Month:
                if (!DateTime.TryParseExact(value, "yyyy-MM", null, System.Globalization.DateTimeStyles.None, out var m)) return null;
                var end = m.AddMonths(1);
                exams = exams.Where(e => e.Date >= m && e.Date < end);
                kh = $"ប្រចាំខែ{KhMonths[m.Month - 1]} ឆ្នាំ{m.Year}";
                en = $"Month of {m:MMMM yyyy}";
                break;
            case RankPeriod.Semester:
                if (!int.TryParse(value, out var semId)) return null;
                var sem = await db.Semesters.Include(s => s.AcademicYear).AsNoTracking().FirstOrDefaultAsync(s => s.Id == semId);
                if (sem == null) return null;
                exams = exams.Where(e => e.SemesterId == semId);
                kh = $"ប្រចាំ {sem.Name} ឆ្នាំសិក្សា {sem.AcademicYear?.Name}";
                en = $"{sem.Name}, academic year {sem.AcademicYear?.Name}";
                break;
            default:
                if (!int.TryParse(value, out var yearId)) return null;
                var year = await db.AcademicYears.AsNoTracking().FirstOrDefaultAsync(y => y.Id == yearId);
                if (year == null) return null;
                var semIds = await db.Semesters.Where(s => s.AcademicYearId == yearId).Select(s => s.Id).ToListAsync();
                exams = exams.Where(e => (e.SemesterId != null && semIds.Contains(e.SemesterId.Value)) ||
                                         (e.SemesterId == null && e.Date >= year.StartDate && e.Date <= year.EndDate));
                kh = $"ប្រចាំឆ្នាំសិក្សា {year.Name}";
                en = $"Academic year {year.Name}";
                break;
        }

        var examIds = await exams.Select(e => e.Id).ToListAsync();
        var grades = await db.Grades.Include(g => g.Exam).Include(g => g.Student)
            .Where(g => examIds.Contains(g.ExamId) && g.Score != null && g.Student!.Status != StudentStatus.Dropped)
            .AsNoTracking().ToListAsync();

        var averages = grades.Where(g => g.Exam!.MaxScore > 0)
            .GroupBy(g => g.StudentId)
            .Select(g => new { Student = g.First().Student!, Avg = Math.Round(g.Average(x => x.Score!.Value / x.Exam!.MaxScore * 100), 2), Count = g.Count() })
            .OrderByDescending(x => x.Avg).ThenBy(x => x.Student.StudentCode)
            .ToList();

        var rows = new List<RankRow>();
        for (int i = 0; i < averages.Count; i++)
        {
            var rank = i > 0 && averages[i].Avg == averages[i - 1].Avg ? rows[i - 1].Rank : i + 1;
            rows.Add(new RankRow(rank, averages[i].Student, averages[i].Avg, averages[i].Count));
        }
        return new RankResult(cls.Name, kh, en, rows);
    }

    public static string RankKh(int rank) => rank switch
    {
        1 => "លេខ ១", 2 => "លេខ ២", 3 => "លេខ ៣", 4 => "លេខ ៤", 5 => "លេខ ៥", _ => $"លេខ {rank}"
    };

    public static string RankEn(int rank) => rank switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{rank}th" };
}
