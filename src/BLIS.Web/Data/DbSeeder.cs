using BLIS.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BLIS.Web.Data;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config, bool demo)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        // SQLite (default) uses EF migrations; SQL Server creates the schema on first run.
        if (db.Database.IsSqlite()) await db.Database.MigrateAsync();
        else await db.Database.EnsureCreatedAsync();

        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var r in new[] { Roles.Admin, Roles.Teacher })
            if (!await roles.RoleExistsAsync(r)) await roles.CreateAsync(new IdentityRole(r));

        var users = sp.GetRequiredService<UserManager<AppUser>>();
        if (!await users.Users.AnyAsync())
        {
            var admin = new AppUser
            {
                UserName = config["Seed:AdminUser"] ?? "admin",
                Email = config["Seed:AdminEmail"] ?? "admin@blis.local",
                FullName = "Administrator",
                EmailConfirmed = true
            };
            var res = await users.CreateAsync(admin, config["Seed:AdminPassword"] ?? "Admin@123");
            if (res.Succeeded) await users.AddToRoleAsync(admin, Roles.Admin);
        }

        if (!await db.Settings.AnyAsync())
        {
            db.Settings.AddRange(
                new AppSetting { Key = SettingsService.SchoolName, Value = "Bright Life International School" },
                new AppSetting { Key = SettingsService.SchoolNameKh, Value = "សាលាអន្តរជាតិប្រាយឡាយ" },
                new AppSetting { Key = SettingsService.SchoolAddress, Value = "ភូមិស្វាយធំ ឃុំអូរដំបង ២ ស្រុកសង្កែ ខេត្តបាត់ដំបង" },
                new AppSetting { Key = SettingsService.TelegramNotifyEnrollment, Value = "true" },
                new AppSetting { Key = SettingsService.TelegramNotifyAbsence, Value = "true" },
                new AppSetting { Key = SettingsService.TelegramNotifyFees, Value = "true" },
                new AppSetting { Key = SettingsService.AbsenceThreshold, Value = "3" },
                new AppSetting { Key = SettingsService.FeeReminderDays, Value = "3" },
                new AppSetting { Key = SettingsService.BackupDaily, Value = "true" },
                new AppSetting { Key = SettingsService.BackupKeepDays, Value = "30" },
                new AppSetting { Key = SettingsService.JobHour, Value = "18" });
            await db.SaveChangesAsync();
        }

        // Upgrade the old placeholder school name to the school's real name
        var nameSetting = await db.Settings.FirstOrDefaultAsync(x => x.Key == SettingsService.SchoolName);
        if (nameSetting?.Value == "BLIS School")
        {
            nameSetting.Value = "Bright Life International School";
            var kh = await db.Settings.FirstOrDefaultAsync(x => x.Key == SettingsService.SchoolNameKh);
            if (kh != null && kh.Value == "សាលា BLIS") kh.Value = "សាលាអន្តរជាតិប្រាយឡាយ";
            await db.SaveChangesAsync();
        }

        // Replace the old placeholder address with the school's real address
        var addr = await db.Settings.FirstOrDefaultAsync(x => x.Key == SettingsService.SchoolAddress);
        if (addr?.Value == "Phnom Penh, Cambodia") { addr.Value = "ភូមិស្វាយធំ ឃុំអូរដំបង ២ ស្រុកសង្កែ ខេត្តបាត់ដំបង"; await db.SaveChangesAsync(); }

        await SeedProgramsAsync(db);

        if (demo && !await db.Students.AnyAsync()) await SeedDemoAsync(db, users);
    }

    /// <summary>Saturday-Sunday classes: 2 hours a day, 8-10 AM and 2-4 PM.</summary>
    public const string WeekendSlots = "08:00-10:00, 14:00-16:00";

    /// <summary>Default study programs of Bright Life International School (seeded once, editable in Courses).</summary>
    private static async Task SeedProgramsAsync(AppDbContext db)
    {
        const string flag = "Seed.Programs.v1";
        if (await db.Settings.AnyAsync(s => s.Key == flag)) return;
        db.Courses.AddRange(
            new Course { Name = "Full-time English", NameKh = "ថ្នាក់ភាសាអង់គ្លេសពេញម៉ោង", ProgramType = ProgramType.FullTime, IsMonthly = true, Price = 18,
                Days = "Mon-Fri", TimeSlots = "07:00-11:00, 13:00-16:00", Description = "Monday-Friday, 7-11 AM and 1-4 PM" },
            new Course { Name = "Chinese (part-time)", NameKh = "ភាសាចិន (ក្រៅម៉ោង)", ProgramType = ProgramType.PartTime, IsMonthly = true, Price = 15,
                Days = "Mon-Fri, Sat-Sun", TimeSlots = "16:00-17:00, 17:00-18:00", WeekendTimeSlots = WeekendSlots },
            new Course { Name = "English (part-time)", NameKh = "ភាសាអង់គ្លេស (ក្រៅម៉ោង)", ProgramType = ProgramType.PartTime, IsMonthly = true, Price = 10,
                Days = "Mon-Fri, Sat-Sun", TimeSlots = "16:00-17:00, 17:00-18:00, 18:00-19:00, 19:00-20:00", WeekendTimeSlots = WeekendSlots },
            new Course { Name = "Computer (part-time)", NameKh = "កុំព្យូទ័រ (ក្រៅម៉ោង)", ProgramType = ProgramType.PartTime, IsMonthly = true, Price = 12.5m,
                Days = "Mon-Fri, Sat-Sun", TimeSlots = "16:00-17:00, 17:00-18:00, 18:00-19:00, 19:00-20:00", WeekendTimeSlots = WeekendSlots });
        db.Settings.Add(new AppSetting { Key = flag, Value = DateTime.Now.ToString("s") });
        await db.SaveChangesAsync();
    }

    private static async Task SeedDemoAsync(AppDbContext db, UserManager<AppUser> users)
    {
        var rnd = new Random(7);
        var year = new AcademicYear { Name = $"{DateTime.Today.Year}-{DateTime.Today.Year + 1}", StartDate = new DateTime(DateTime.Today.Year, 10, 1), EndDate = new DateTime(DateTime.Today.Year + 1, 7, 31), IsCurrent = true };
        year.Semesters.Add(new Semester { Name = "Semester 1", StartDate = year.StartDate, EndDate = year.StartDate.AddMonths(4) });
        year.Semesters.Add(new Semester { Name = "Semester 2", StartDate = year.StartDate.AddMonths(4), EndDate = year.EndDate });
        db.AcademicYears.Add(year);

        var subjects = new[] { ("KH", "Khmer", "ភាសាខ្មែរ"), ("MATH", "Mathematics", "គណិតវិទ្យា"), ("ENG", "English", "ភាសាអង់គ្លេស"), ("SCI", "Science", "វិទ្យាសាស្ត្រ"), ("ICT", "Computer", "កុំព្យូទ័រ") }
            .Select(s => new Subject { Code = s.Item1, Name = s.Item2, NameKh = s.Item3 }).ToList();
        db.Subjects.AddRange(subjects);

        var teachers = new[] { ("Chan Sopheak", "ចាន់ សុភ័ក្រ", Gender.Female), ("Kim Dara", "គីម ដារា", Gender.Male), ("Long Sreymom", "ឡុង ស្រីមុំ", Gender.Female), ("Heng Vuthy", "ហេង វុទ្ធី", Gender.Male) }
            .Select((t, i) => new Teacher { Code = $"T{i + 1:000}", FullName = t.Item1, FullNameKh = t.Item2, Gender = t.Item3, Phone = $"01{rnd.Next(1000000, 9999999)}", BaseSalary = 300, HourlyRate = 8 }).ToList();
        db.Teachers.AddRange(teachers);

        var classes = new[] { "Grade 7A", "Grade 8A", "Grade 9A" }
            .Select((c, i) => new SchoolClass { Name = c, GradeLevel = c[..7], Room = $"R{101 + i}", AcademicYear = year, HomeroomTeacher = teachers[i] }).ToList();
        db.Classes.AddRange(classes);

        var courses = new[]
        {
            new Course { Name = "English for Beginners", NameKh = "អង់គ្លេសកម្រិតដំបូង", DurationWeeks = 12, TotalHours = 48, Price = 60, Teacher = teachers[2], StartDate = DateTime.Today.AddDays(-30), EndDate = DateTime.Today.AddDays(54) },
            new Course { Name = "Computer Basics", NameKh = "កុំព្យូទ័រមូលដ្ឋាន", DurationWeeks = 8, TotalHours = 32, Price = 45, Teacher = teachers[3], StartDate = DateTime.Today.AddDays(-14), EndDate = DateTime.Today.AddDays(42) }
        };
        db.Courses.AddRange(courses);

        string[] last = { "Sok", "Chan", "Kim", "Heng", "Lim", "Seng", "Chea", "Vann", "Meas", "Ouk" };
        string[] lastKh = { "សុខ", "ចាន់", "គីម", "ហេង", "លឹម", "សេង", "ជា", "វ៉ាន់", "មាស", "អ៊ុក" };
        string[] first = { "Dara", "Sophea", "Rithy", "Bopha", "Vannak", "Sreyneang", "Piseth", "Chenda", "Kosal", "Malis", "Visal", "Sokha" };
        string[] firstKh = { "ដារា", "សុភា", "រិទ្ធី", "បុប្ផា", "វណ្ណៈ", "ស្រីនាង", "ពិសិដ្ឋ", "ចិន្តា", "កុសល", "ម្លិះ", "វិសាល", "សុខា" };
        var students = new List<Student>();
        for (int i = 0; i < 36; i++)
        {
            int l = rnd.Next(last.Length), f = rnd.Next(first.Length);
            students.Add(new Student
            {
                StudentCode = $"BL{DateTime.Today:yy}{i + 1:0000}", LastName = last[l], FirstName = first[f], NameKh = $"{lastKh[l]} {firstKh[f]}",
                Gender = f % 2 == 0 ? Gender.Male : Gender.Female, DateOfBirth = new DateTime(2011 + rnd.Next(3), rnd.Next(1, 13), rnd.Next(1, 28)),
                Class = classes[i % 3], ParentName = $"{last[l]} {first[rnd.Next(first.Length)]}", ParentPhone = $"09{rnd.Next(1000000, 9999999)}",
                Address = "Phnom Penh", EnrolledDate = year.StartDate
            });
        }
        db.Students.AddRange(students);
        await db.SaveChangesAsync();

        foreach (var s in students.Take(12)) db.CourseEnrollments.Add(new CourseEnrollment { Student = s, Course = courses[s.Id % 2] });

        // Timetable
        var days = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        foreach (var c in classes)
            foreach (var d in days)
                for (int p = 0; p < 3; p++)
                {
                    var sub = subjects[(p + (int)d + c.Id) % subjects.Count];
                    db.Timetable.Add(new TimetableEntry { Class = c, Subject = sub, Teacher = teachers[(p + c.Id) % teachers.Count], Day = d, StartTime = TimeSpan.FromHours(7 + p * 1.5), EndTime = TimeSpan.FromHours(8.5 + p * 1.5), Room = c.Room });
                }

        // Attendance for the last 14 school days
        for (int d = 14; d >= 1; d--)
        {
            var date = DateTime.Today.AddDays(-d);
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            foreach (var s in students)
            {
                var roll = rnd.Next(100);
                var st = roll < 85 ? AttendanceStatus.Present : roll < 91 ? AttendanceStatus.Late : roll < 96 ? AttendanceStatus.Permission : AttendanceStatus.Absent;
                db.Attendance.Add(new AttendanceRecord { Student = s, ClassId = s.ClassId, Date = date, Status = st, RecordedBy = "admin" });
            }
        }

        // Exams and grades
        var sem = year.Semesters[0];
        foreach (var c in classes)
            foreach (var sub in subjects.Take(3))
            {
                var exam = new Exam { Name = "Midterm", Semester = sem, Class = c, Subject = sub, Date = DateTime.Today.AddDays(-7), MaxScore = 100 };
                foreach (var s in students.Where(x => x.ClassId == c.Id)) exam.Grades.Add(new Grade { Student = s, Score = rnd.Next(45, 100) });
                db.Exams.Add(exam);
            }

        // Fees and payments
        int rc = 1;
        foreach (var s in students)
        {
            var fee = new Fee { Student = s, Description = "Tuition - Term 1", Amount = 120, DueDate = DateTime.Today.AddDays(rnd.Next(-10, 20)), AcademicYear = year };
            var paid = rnd.Next(3) switch { 0 => 0m, 1 => 60m, _ => 120m };
            if (paid > 0) fee.Payments.Add(new Payment { Amount = paid, PaidAt = DateTime.Today.AddDays(-rnd.Next(1, 25)), ReceiptNo = $"RC{DateTime.Today:yyMM}{rc++:0000}", ReceivedBy = "admin" });
            db.Fees.Add(fee);
        }

        foreach (var t in teachers)
            for (int d = 1; d <= 10; d++)
                db.TeachingLogs.Add(new TeachingLog { Teacher = t, Date = DateTime.Today.AddDays(-d), Hours = rnd.Next(2, 6) });

        for (int m = 5; m >= 0; m--)
        {
            var date = DateTime.Today.AddMonths(-m);
            db.Transactions.Add(new FinanceTransaction { Type = TransactionType.Expense, Category = "Electricity", Amount = rnd.Next(80, 150), Date = date, Description = "Electricity bill" });
            db.Transactions.Add(new FinanceTransaction { Type = TransactionType.Expense, Category = "Supplies", Amount = rnd.Next(40, 120), Date = date, Description = "Office supplies" });
            db.Transactions.Add(new FinanceTransaction { Type = TransactionType.Income, Category = "Donation", Amount = rnd.Next(0, 300), Date = date, Description = "Donation" });
        }

        db.Applications.Add(new EnrollmentApplication { LastName = "Ny", FirstName = "Sovann", NameKh = "នី សុវណ្ណ", Gender = Gender.Male, ParentPhone = "012888999", DesiredClass = classes[0] });
        db.Announcements.Add(new Announcement { Title = "Parent meeting", Message = "Monthly parent-teacher meeting", EventDate = DateTime.Today.AddDays(5).AddHours(8), Location = "Main hall", CreatedBy = "admin" });
        await db.SaveChangesAsync();

        var teacherUser = new AppUser { UserName = "teacher", Email = "teacher@blis.local", FullName = teachers[0].FullName, TeacherId = teachers[0].Id, EmailConfirmed = true };
        if ((await users.CreateAsync(teacherUser, "Teacher@123")).Succeeded) await users.AddToRoleAsync(teacherUser, Roles.Teacher);
    }
}
