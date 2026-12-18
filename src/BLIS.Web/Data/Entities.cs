using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace BLIS.Web.Data;

public class AppUser : IdentityUser
{
    [MaxLength(150)] public string FullName { get; set; } = "";
    public int? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public bool IsActive { get; set; } = true;
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Teacher = "Teacher";
}

public enum Gender { Male, Female }
public enum StudentStatus { Active, Graduated, Dropped, Suspended }
public enum AttendanceStatus { Present, Absent, Permission, Late }
public enum ApplicationStatus { Pending, Approved, Rejected }
public enum EnrollmentStatus { Active, Completed, Dropped }
public enum PromotionResult { Promoted, Repeated, Graduated }
public enum TransactionType { Income, Expense }
public enum LeaveStatus { Pending, Approved, Rejected }
public enum PaymentMethod { Cash, ABA, Wing, ACLEDA, BankTransfer, Other }
public enum TeachingType { FullTime, PartTime, Weekend }
public enum ProgramType { FullTime, PartTime }

public class AcademicYear
{
    public int Id { get; set; }
    [Required, MaxLength(50)] public string Name { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public List<Semester> Semesters { get; set; } = new();
}

public class Semester
{
    public int Id { get; set; }
    public int AcademicYearId { get; set; }
    public AcademicYear? AcademicYear { get; set; }
    [Required, MaxLength(50)] public string Name { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public class Subject
{
    public int Id { get; set; }
    [MaxLength(20)] public string Code { get; set; } = "";
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    [MaxLength(100)] public string NameKh { get; set; } = "";
}

public class Teacher
{
    public int Id { get; set; }
    [MaxLength(20)] public string Code { get; set; } = "";
    [Required, MaxLength(150)] public string FullName { get; set; } = "";
    [MaxLength(150)] public string FullNameKh { get; set; } = "";
    public Gender Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    [MaxLength(100)] public string EducationLevel { get; set; } = "";
    public TeachingType TeachingType { get; set; }
    [MaxLength(30)] public string Phone { get; set; } = "";
    [MaxLength(150)] public string Email { get; set; } = "";
    [MaxLength(300)] public string Address { get; set; } = "";
    public decimal BaseSalary { get; set; }
    public decimal HourlyRate { get; set; }
    public DateTime HireDate { get; set; } = DateTime.Today;
    [MaxLength(300)] public string? PhotoPath { get; set; }
    public bool IsActive { get; set; } = true;
    public string Display => string.IsNullOrWhiteSpace(FullNameKh) ? FullName : $"{FullNameKh} ({FullName})";
}

public class SchoolClass
{
    public int Id { get; set; }
    [Required, MaxLength(50)] public string Name { get; set; } = "";
    [MaxLength(30)] public string GradeLevel { get; set; } = "";
    [MaxLength(30)] public string Room { get; set; } = "";
    public int? AcademicYearId { get; set; }
    public AcademicYear? AcademicYear { get; set; }
    public int? HomeroomTeacherId { get; set; }
    public Teacher? HomeroomTeacher { get; set; }
    public List<Student> Students { get; set; } = new();
}

public class Course
{
    public int Id { get; set; }
    [Required, MaxLength(150)] public string Name { get; set; } = "";
    [MaxLength(150)] public string NameKh { get; set; } = "";
    [MaxLength(1000)] public string Description { get; set; } = "";
    public int DurationWeeks { get; set; }
    public int TotalHours { get; set; }
    public decimal Price { get; set; }
    /// <summary>True when Price is per month (study programs), false for a one-time course price.</summary>
    public bool IsMonthly { get; set; }
    public ProgramType ProgramType { get; set; } = ProgramType.PartTime;
    /// <summary>Comma separated day options, e.g. "Mon-Fri, Sat-Sun".</summary>
    [MaxLength(200)] public string Days { get; set; } = "";
    /// <summary>Comma separated time slots, e.g. "16:00-17:00, 17:00-18:00".</summary>
    [MaxLength(500)] public string TimeSlots { get; set; } = "";
    /// <summary>Saturday-Sunday time slots when they differ from the weekday ones (e.g. "08:00-10:00, 14:00-16:00"). Empty = same as TimeSlots.</summary>
    [MaxLength(500)] public string WeekendTimeSlots { get; set; } = "";

    /// <summary>The time slots offered on the given study days ("Mon-Fri" or "Sat-Sun").</summary>
    public string SlotsFor(string? days) => days == "Sat-Sun" && !string.IsNullOrWhiteSpace(WeekendTimeSlots) ? WeekendTimeSlots : TimeSlots;

    /// <summary>Every slot of the course, weekday and weekend.</summary>
    public string AllSlots => string.IsNullOrWhiteSpace(WeekendTimeSlots) ? TimeSlots : $"{TimeSlots}, {WeekendTimeSlots}";
    public int? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public List<CourseEnrollment> Enrollments { get; set; } = new();
}

public class Student
{
    public int Id { get; set; }
    [Required, MaxLength(20)] public string StudentCode { get; set; } = "";
    [Required, MaxLength(100)] public string FirstName { get; set; } = "";
    [Required, MaxLength(100)] public string LastName { get; set; } = "";
    [MaxLength(150)] public string NameKh { get; set; } = "";
    public Gender Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    [MaxLength(200)] public string PlaceOfBirth { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
    [MaxLength(150)] public string FatherName { get; set; } = "";
    [MaxLength(150)] public string MotherName { get; set; } = "";
    [MaxLength(150)] public string ParentName { get; set; } = "";
    [MaxLength(30)] public string ParentPhone { get; set; } = "";
    [MaxLength(30)] public string ParentPhone2 { get; set; } = "";
    [MaxLength(300)] public string Address { get; set; } = "";
    [MaxLength(100)] public string StudyTime { get; set; } = "";
    [MaxLength(300)] public string? PhotoPath { get; set; }
    public int? ClassId { get; set; }
    public SchoolClass? Class { get; set; }
    public StudentStatus Status { get; set; } = StudentStatus.Active;
    public DateTime EnrolledDate { get; set; } = DateTime.Today;
    public string FullName => $"{LastName} {FirstName}";
    public string Display => string.IsNullOrWhiteSpace(NameKh) ? FullName : $"{NameKh} ({FullName})";
}

public class StudentClassHistory
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int? FromClassId { get; set; }
    public SchoolClass? FromClass { get; set; }
    public int? ToClassId { get; set; }
    public SchoolClass? ToClass { get; set; }
    public int? AcademicYearId { get; set; }
    public AcademicYear? AcademicYear { get; set; }
    public PromotionResult Result { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
    [MaxLength(300)] public string Note { get; set; } = "";
}

public class EnrollmentApplication
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string FirstName { get; set; } = "";
    [Required, MaxLength(100)] public string LastName { get; set; } = "";
    [MaxLength(150)] public string NameKh { get; set; } = "";
    public Gender Gender { get; set; }
    public DateTime? DateOfBirth { get; set; }
    [MaxLength(200)] public string PlaceOfBirth { get; set; } = "";
    [MaxLength(30)] public string Phone { get; set; } = "";
    [MaxLength(150)] public string FatherName { get; set; } = "";
    [MaxLength(150)] public string MotherName { get; set; } = "";
    [MaxLength(150)] public string ParentName { get; set; } = "";
    [MaxLength(30)] public string ParentPhone { get; set; } = "";
    [MaxLength(30)] public string ParentPhone2 { get; set; } = "";
    [MaxLength(300)] public string Address { get; set; } = "";
    [MaxLength(100)] public string StudyTime { get; set; } = "";
    public decimal Price { get; set; }
    public decimal PaidAmount { get; set; }
    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.ACLEDA;
    [MaxLength(30)] public string? ReceiptNo { get; set; }
    [MaxLength(300)] public string? PhotoPath { get; set; }
    public int? DesiredClassId { get; set; }
    public SchoolClass? DesiredClass { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    [MaxLength(1000)] public string Note { get; set; } = "";
    public ApplicationStatus Status { get; set; } = ApplicationStatus.Pending;
    public DateTime AppliedAt { get; set; } = DateTime.Now;
    public DateTime? ReviewedAt { get; set; }
    [MaxLength(100)] public string? ReviewedBy { get; set; }
    public int? StudentId { get; set; }
    /// <summary>Every course chosen on the form (one student can study several courses). Old applications may have none: then CourseId/StudyTime/Price describe the single course.</summary>
    public List<ApplicationCourse> Courses { get; set; } = new();

    /// <summary>The course lines of this application, also for old single-course applications.</summary>
    public List<ApplicationCourse> CourseLines() => Courses.Count > 0 ? Courses.OrderBy(c => c.Id == 0 ? int.MaxValue : c.Id).ToList()
        : CourseId == null ? new() : new() { new ApplicationCourse { CourseId = CourseId.Value, Course = Course, StudyTime = StudyTime, Price = Price } };
}

/// <summary>One course on an enrollment application, with its own study time and price.</summary>
public class ApplicationCourse
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public EnrollmentApplication? Application { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    [MaxLength(100)] public string StudyTime { get; set; } = "";
    public decimal Price { get; set; }
}

public class CourseEnrollment
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int CourseId { get; set; }
    public Course? Course { get; set; }
    public DateTime EnrolledDate { get; set; } = DateTime.Today;
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
    /// <summary>Days and time slot for this course (e.g. "Mon-Fri 07:00-11:00"); each course of a student can have its own.</summary>
    [MaxLength(100)] public string StudyTime { get; set; } = "";
    public DateTime? CompletedDate { get; set; }
    [MaxLength(30)] public string? CertificateNo { get; set; }
    [MaxLength(30)] public string FinalGrade { get; set; } = "";
}

public class TimetableEntry
{
    public int Id { get; set; }
    public int? ClassId { get; set; }
    public SchoolClass? Class { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public int? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public DayOfWeek Day { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    [MaxLength(30)] public string Room { get; set; } = "";
}

public class AttendanceRecord
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public int? ClassId { get; set; }
    public SchoolClass? Class { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public DateTime Date { get; set; }
    public AttendanceStatus Status { get; set; }
    [MaxLength(300)] public string Note { get; set; } = "";
    [MaxLength(100)] public string RecordedBy { get; set; } = "";
}

public class Exam
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    public int? SemesterId { get; set; }
    public Semester? Semester { get; set; }
    public int? ClassId { get; set; }
    public SchoolClass? Class { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal MaxScore { get; set; } = 100;
    public List<Grade> Grades { get; set; } = new();
}

public class Grade
{
    public int Id { get; set; }
    public int ExamId { get; set; }
    public Exam? Exam { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    public decimal? Score { get; set; }
    [MaxLength(200)] public string Remark { get; set; } = "";
}

public class Fee
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public Student? Student { get; set; }
    [Required, MaxLength(200)] public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal Discount { get; set; }
    public DateTime DueDate { get; set; } = DateTime.Today;
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    public int? AcademicYearId { get; set; }
    public AcademicYear? AcademicYear { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public List<Payment> Payments { get; set; } = new();
    public decimal Paid => Payments.Sum(p => p.Amount);
    public decimal Balance => Amount - Discount - Paid;
}

public class Payment
{
    public int Id { get; set; }
    public int FeeId { get; set; }
    public Fee? Fee { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.Now;
    public PaymentMethod Method { get; set; }
    [MaxLength(30)] public string ReceiptNo { get; set; } = "";
    [MaxLength(100)] public string ReceivedBy { get; set; } = "";
    [MaxLength(300)] public string Note { get; set; } = "";
}

public class TeachingLog
{
    public int Id { get; set; }
    public int TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal Hours { get; set; }
    public int? SubjectId { get; set; }
    public Subject? Subject { get; set; }
    public int? ClassId { get; set; }
    public SchoolClass? Class { get; set; }
    public int? CourseId { get; set; }
    public Course? Course { get; set; }
    [MaxLength(300)] public string Note { get; set; } = "";
}

public class SalaryPayment
{
    public int Id { get; set; }
    public int TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    [MaxLength(7)] public string Month { get; set; } = ""; // yyyy-MM
    public decimal BaseSalary { get; set; }
    public decimal Hours { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal Bonus { get; set; }
    public decimal Deduction { get; set; }
    public decimal Total { get; set; }
    public DateTime PaidAt { get; set; } = DateTime.Now;
    [MaxLength(300)] public string Note { get; set; } = "";
}

public class FinanceTransaction
{
    public int Id { get; set; }
    public TransactionType Type { get; set; }
    [Required, MaxLength(100)] public string Category { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    [MaxLength(500)] public string Description { get; set; } = "";
    [MaxLength(50)] public string Reference { get; set; } = "";
    public bool IsAuto { get; set; }
}

public class LeaveRequest
{
    public int Id { get; set; }
    public int? StudentId { get; set; }
    public Student? Student { get; set; }
    public int? TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public DateTime FromDate { get; set; } = DateTime.Today;
    public DateTime ToDate { get; set; } = DateTime.Today;
    [Required, MaxLength(1000)] public string Reason { get; set; } = "";
    public LeaveStatus Status { get; set; } = LeaveStatus.Pending;
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    [MaxLength(100)] public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    [MaxLength(300)] public string ReviewNote { get; set; } = "";
}

public class Announcement
{
    public int Id { get; set; }
    [Required, MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string Message { get; set; } = "";
    public DateTime? EventDate { get; set; }
    [MaxLength(200)] public string Location { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    [MaxLength(100)] public string CreatedBy { get; set; } = "";
    public bool SentToTelegram { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    [MaxLength(100)] public string UserName { get; set; } = "";
    [MaxLength(20)] public string Action { get; set; } = "";
    [MaxLength(100)] public string Entity { get; set; } = "";
    [MaxLength(50)] public string EntityId { get; set; } = "";
    public string Changes { get; set; } = "";
    public DateTime Timestamp { get; set; } = DateTime.Now;
}

public class AppSetting
{
    [Key, MaxLength(100)] public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

public class NotificationLog
{
    public int Id { get; set; }
    [MaxLength(100)] public string Kind { get; set; } = "";
    [MaxLength(100)] public string RefKey { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.Now;
}

/// <summary>A place where teachers are allowed to check in (circle around a GPS point).</summary>
public class CheckInZone
{
    public int Id { get; set; }
    [Required, MaxLength(100)] public string Name { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public int RadiusMeters { get; set; } = 100;
    public bool IsActive { get; set; } = true;
}

/// <summary>One teaching session: check-in and check-out with the GPS position of each.</summary>
public class TeacherCheckIn
{
    public int Id { get; set; }
    public int TeacherId { get; set; }
    public Teacher? Teacher { get; set; }
    public int? ZoneId { get; set; }
    public CheckInZone? Zone { get; set; }
    public DateTime CheckInAt { get; set; }
    public double InLatitude { get; set; }
    public double InLongitude { get; set; }
    public double InAccuracy { get; set; }
    public double InDistance { get; set; }
    public DateTime? CheckOutAt { get; set; }
    public double? OutLatitude { get; set; }
    public double? OutLongitude { get; set; }
    public double? OutAccuracy { get; set; }
    public double? OutDistance { get; set; }
    /// <summary>True when admin entered the check-out time by hand (teacher forgot).</summary>
    public bool ManualCheckOut { get; set; }
    public decimal Hours { get; set; }
    /// <summary>The TeachingLog row created for salary (plain id, no foreign key so the log can be deleted freely).</summary>
    public int? TeachingLogId { get; set; }
    [MaxLength(300)] public string Note { get; set; } = "";
}
