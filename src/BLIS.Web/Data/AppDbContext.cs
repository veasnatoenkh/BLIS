using System.Text.Json;
using BLIS.Web.Services;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace BLIS.Web.Data;

public class AppDbContext : IdentityDbContext<AppUser>
{
    private readonly ICurrentUser? _currentUser;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUser? currentUser = null) : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<Semester> Semesters => Set<Semester>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<Teacher> Teachers => Set<Teacher>();
    public DbSet<SchoolClass> Classes => Set<SchoolClass>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentClassHistory> StudentClassHistories => Set<StudentClassHistory>();
    public DbSet<EnrollmentApplication> Applications => Set<EnrollmentApplication>();
    public DbSet<CourseEnrollment> CourseEnrollments => Set<CourseEnrollment>();
    public DbSet<ApplicationCourse> ApplicationCourses => Set<ApplicationCourse>();
    public DbSet<TimetableEntry> Timetable => Set<TimetableEntry>();
    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();
    public DbSet<Exam> Exams => Set<Exam>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<Fee> Fees => Set<Fee>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<TeachingLog> TeachingLogs => Set<TeachingLog>();
    public DbSet<CheckInZone> CheckInZones => Set<CheckInZone>();
    public DbSet<TeacherCheckIn> TeacherCheckIns => Set<TeacherCheckIn>();
    public DbSet<SalaryPayment> SalaryPayments => Set<SalaryPayment>();
    public DbSet<FinanceTransaction> Transactions => Set<FinanceTransaction>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        foreach (var p in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            p.SetPrecision(18);
        foreach (var p in b.Model.GetEntityTypes().SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
            p.SetScale(2);

        b.Entity<Student>().HasIndex(s => s.StudentCode).IsUnique();
        b.Entity<Student>().Ignore(s => s.FullName).Ignore(s => s.Display);
        b.Entity<Teacher>().Ignore(s => s.Display);
        b.Entity<Fee>().Ignore(f => f.Paid).Ignore(f => f.Balance);
        b.Entity<Course>().Ignore(c => c.AllSlots);
        b.Entity<AttendanceRecord>().HasIndex(a => new { a.StudentId, a.Date, a.ClassId, a.CourseId });
        b.Entity<Grade>().HasIndex(g => new { g.ExamId, g.StudentId }).IsUnique();
        b.Entity<Payment>().HasIndex(p => p.ReceiptNo);
        b.Entity<TeacherCheckIn>().HasIndex(c => new { c.TeacherId, c.CheckInAt });

        // Avoid multiple cascade paths (SQL Server): restrict deletes on optional relations
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys())
                     .Where(fk => !fk.IsOwnership && fk.DeleteBehavior == DeleteBehavior.Cascade
                                  && !fk.DeclaringEntityType.ClrType.Namespace!.StartsWith("Microsoft")))
        {
            var keep = (fk.DeclaringEntityType.ClrType == typeof(Grade) && fk.PrincipalEntityType.ClrType == typeof(Exam))
                       || (fk.DeclaringEntityType.ClrType == typeof(Payment) && fk.PrincipalEntityType.ClrType == typeof(Fee))
                       || (fk.DeclaringEntityType.ClrType == typeof(Semester) && fk.PrincipalEntityType.ClrType == typeof(AcademicYear))
                       || (fk.DeclaringEntityType.ClrType == typeof(ApplicationCourse) && fk.PrincipalEntityType.ClrType == typeof(EnrollmentApplication));
            if (!keep) fk.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }

    public override async Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var logs = BuildAudit();
        var result = await base.SaveChangesAsync(ct);
        if (logs.Count > 0)
        {
            foreach (var (log, entry) in logs)
            {
                if (log.Action == "Create")
                    log.EntityId = string.Join(",", entry.Properties.Where(p => p.Metadata.IsPrimaryKey()).Select(p => p.CurrentValue?.ToString()));
                AuditLogs.Add(log);
            }
            await base.SaveChangesAsync(ct);
        }
        return result;
    }

    private static readonly HashSet<string> SkipProps = new() { "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "Value" };

    private List<(AuditLog, EntityEntry)> BuildAudit()
    {
        ChangeTracker.DetectChanges();
        var user = _currentUser?.UserName ?? "system";
        var list = new List<(AuditLog, EntityEntry)>();
        foreach (var e in ChangeTracker.Entries())
        {
            if (e.Entity is AuditLog or NotificationLog || e.State is EntityState.Detached or EntityState.Unchanged) continue;
            if (e.Metadata.ClrType.Namespace?.StartsWith("Microsoft") == true) continue;
            var action = e.State switch { EntityState.Added => "Create", EntityState.Deleted => "Delete", _ => "Update" };
            var changes = new Dictionary<string, object?>();
            foreach (var p in e.Properties)
            {
                if (SkipProps.Contains(p.Metadata.Name) && e.Entity is not AppSetting) continue;
                if (e.Entity is AppSetting && p.Metadata.Name == "Value") { changes["Value"] = "***"; continue; }
                if (e.State == EntityState.Modified)
                {
                    if (!p.IsModified || Equals(p.OriginalValue, p.CurrentValue)) continue;
                    changes[p.Metadata.Name] = new { from = p.OriginalValue, to = p.CurrentValue };
                }
                else changes[p.Metadata.Name] = e.State == EntityState.Deleted ? p.OriginalValue : p.CurrentValue;
            }
            if (e.State == EntityState.Modified && changes.Count == 0) continue;
            var log = new AuditLog
            {
                UserName = user,
                Action = action,
                Entity = e.Metadata.ClrType.Name,
                EntityId = string.Join(",", e.Properties.Where(p => p.Metadata.IsPrimaryKey()).Select(p => p.CurrentValue?.ToString())),
                Changes = JsonSerializer.Serialize(changes),
                Timestamp = DateTime.Now
            };
            list.Add((log, e));
        }
        return list;
    }
}
