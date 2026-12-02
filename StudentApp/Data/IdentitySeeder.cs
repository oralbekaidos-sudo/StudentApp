using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentApp.Models;
using StudentApp.Services;

namespace StudentApp.Data;

public static class IdentitySeeder
{
    public const string AdminRole = "Admin";
    public const string TeacherRole = "Teacher";
    public const string StudentRole = "Student";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        var db = sp.GetRequiredService<AppDbContext>();

        // Миграция әр іске қосылғанда емес — тек Database:ApplyMigrationsOnStartup = true болса
        if (config.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
        {
            logger.LogInformation("Миграциялар қолданылуда...");
            await db.Database.MigrateAsync();
        }

        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            logger.LogCritical("Дерекқорда қолданылмаған миграциялар бар: {Migrations}. " +
                               "Алдымен 'dotnet ef database update' орындаңыз (README).", string.Join(", ", pending));
            return;
        }

        // 0. Іздеу индексі топ атауын қамтымаса (8-аптаға дейін қосылған студенттер), қайта есептеледі.
        //    SQL lower() кириллицаны кіші әріпке айналдырмайды, сондықтан бұл C#-та жасалады.
        var stale = await db.Students.Include(s => s.Group).ThenInclude(g => g!.Specialty)
            .ToListAsync();
        var staleIds = stale.Where(s => s.SearchIndex != Student.BuildSearchIndex(s.FirstName, s.LastName,
                s.Group?.Specialty?.Name, s.Group?.Name))
            .Select(s => s.GroupId).Distinct().ToList();
        if (staleIds.Count > 0)
        {
            db.ChangeTracker.Clear();
            await db.RebuildSearchIndexAsync(staleIds);
            db.ChangeTracker.Clear();
            logger.LogInformation("Іздеу индексі жаңартылды ({Count} топ)", staleIds.Count);
        }

        // 1. Рөлдер: тек жоқ болса ғана құрылады (бір рет)
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { AdminRole, TeacherRole, StudentRole })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Рөл құрылды: {Role}", role);
            }
        }

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

        // 2. Admin пайдаланушысы — деректер кодта ЕМЕС, User Secrets / env айнымалыларынан алынады
        var adminEmail = config["SeedAdmin:Email"];
        var adminPassword = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning("SeedAdmin:Email/Password бапталмаған — Admin пайдаланушысы құрылмады. README қараңыз.");
        }
        else
        {
            var admin = await EnsureUserAsync(userManager, adminEmail, adminPassword, "System", "Admin", logger);
            if (admin is not null && !await userManager.IsInRoleAsync(admin, AdminRole))
                await userManager.AddToRoleAsync(admin, AdminRole);
        }

        // 3. Демо деректер (тек Database:SeedDemoData = true болса, әдетте Development-та)
        if (config.GetValue<bool>("Database:SeedDemoData"))
            await SeedDemoDataAsync(db, userManager, config, logger);
    }

    private static async Task<ApplicationUser?> EnsureUserAsync(UserManager<ApplicationUser> users, string email,
        string password, string first, string last, ILogger logger)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is not null) return user;

        user = new ApplicationUser
        {
            UserName = email, Email = email, EmailConfirmed = true, FirstName = first, LastName = last
        };
        var result = await users.CreateAsync(user, password);
        if (result.Succeeded) return user;

        logger.LogError("Пайдаланушы құрылмады ({Email}): {Errors}", email,
            string.Join("; ", result.Errors.Select(e => e.Description)));
        return null;
    }

    private static async Task SeedDemoDataAsync(AppDbContext db, UserManager<ApplicationUser> users,
        IConfiguration config, ILogger logger)
    {
        if (await db.Teachers.AnyAsync()) return; // бір рет қана

        logger.LogInformation("Демо деректер қосылуда (оқытушылар, пәндер, кесте, бағалар)...");
        var year = Lookups.CurrentAcademicYear();
        var semester = Lookups.CurrentSemester();

        var teachers = new[]
        {
            new Teacher { FirstName = "Ерлан", LastName = "Сәрсенов", Position = "Аға оқытушы", Email = "teacher@studentapp.kz", FacultyId = 1 },
            new Teacher { FirstName = "Гүлнар", LastName = "Байжанова", Position = "Доцент, PhD", Email = "g.baizhanova@studentapp.kz", FacultyId = 1 },
            new Teacher { FirstName = "Асқар", LastName = "Темірхан", Position = "Профессор", Email = "a.temirkhan@studentapp.kz", FacultyId = 2 },
        };
        var subjects = new[]
        {
            new Subject { Code = "NET301", Name = ".NET платформасында бағдарламалау", Credits = 5 },
            new Subject { Code = "DB202", Name = "Дерекқорлар", Credits = 5 },
            new Subject { Code = "WEB303", Name = "Веб-технологиялар", Credits = 4 },
            new Subject { Code = "MATH201", Name = "Дискретті математика", Credits = 4 },
            new Subject { Code = "NET210", Name = "Компьютерлік желілер", Credits = 5 },
            new Subject { Code = "SEC220", Name = "Ақпаратты қорғау негіздері", Credits = 5 },
        };
        db.Teachers.AddRange(teachers);
        db.Subjects.AddRange(subjects);
        await db.SaveChangesAsync();

        TeachingAssignment A(int subj, int group, int teacher) => new()
        {
            SubjectId = subjects[subj].Id, GroupId = group, TeacherId = teachers[teacher].Id, AcademicYear = year, Semester = semester
        };
        var assignments = new[]
        {
            A(0, 1, 0), A(1, 1, 1), A(2, 1, 0), A(3, 1, 2), // ИСК243
            A(4, 2, 2), A(1, 2, 1),                          // ВТ241
            A(5, 3, 1),                                      // ИБ242
        };
        db.TeachingAssignments.AddRange(assignments);
        await db.SaveChangesAsync();

        ScheduleEntry S(int a, int day, int h, int m, string room, LessonType t) => new()
        {
            TeachingAssignmentId = assignments[a].Id, DayOfWeek = day, StartTime = new TimeOnly(h, m),
            EndTime = new TimeOnly(h, m).AddMinutes(50), Room = room, LessonType = t
        };
        db.ScheduleEntries.AddRange(
            S(0, 1, 8, 30, "301", LessonType.Lecture), S(0, 3, 10, 20, "Зерт-2", LessonType.Lab),
            S(1, 1, 9, 25, "214", LessonType.Lecture), S(1, 4, 8, 30, "214", LessonType.Practice),
            S(2, 2, 8, 30, "301", LessonType.Lecture), S(2, 5, 11, 15, "Зерт-1", LessonType.Lab),
            S(3, 2, 10, 20, "105", LessonType.Practice),
            S(4, 1, 11, 15, "Зерт-3", LessonType.Lab), S(4, 3, 8, 30, "220", LessonType.Lecture),
            S(5, 2, 11, 15, "214", LessonType.Lecture),
            S(6, 4, 10, 20, "118", LessonType.Lecture));

        // Бағалар мен қатысу: детерминирленген "кездейсоқ" мәндер (әр іске қосуда бірдей)
        var rnd = new Random(2026);
        var today = DateOnly.FromDateTime(DateTime.Today);
        foreach (var a in assignments)
        {
            var studentIds = await db.Students.Where(s => s.GroupId == a.GroupId).Select(s => s.Id).ToListAsync();
            foreach (var sid in studentIds)
            {
                var rk1 = rnd.Next(45, 101);
                var rk2 = rnd.Next(45, 101);
                db.Grades.Add(new Grade
                {
                    TeachingAssignmentId = a.Id, StudentId = sid, Rk1 = rk1, Rk2 = rk2,
                    Exam = a.Id % 2 == 0 ? rnd.Next(40, 101) : null
                });
                for (var w = 1; w <= 6; w++)
                {
                    var roll = rnd.Next(100);
                    db.Attendance.Add(new AttendanceRecord
                    {
                        TeachingAssignmentId = a.Id, StudentId = sid, Date = today.AddDays(-7 * w),
                        Status = roll < 80 ? AttendanceStatus.Present : roll < 88 ? AttendanceStatus.Late
                               : roll < 95 ? AttendanceStatus.Absent : AttendanceStatus.Excused
                    });
                }
            }
        }

        db.Announcements.AddRange(
            new Announcement { Title = "Аралық бақылау кестесі", Body = "РК1 аралық бақылауы келесі аптада өтеді. Кестені оқытушыларыңыздан нақтылаңыз.", Audience = AnnouncementAudience.All },
            new Announcement { Title = "ИСК243 тобына", Body = ".NET пәні бойынша жоба қорғауы жұма күні 301 аудиторияда.", Audience = AnnouncementAudience.Group, GroupId = 1 },
            new Announcement { Title = "Оқытушылар жиналысы", Body = "Кафедра отырысы сәрсенбі 15:00-де.", Audience = AnnouncementAudience.Teachers });
        await db.SaveChangesAsync();

        // Демо аккаунттар — құпиясөздер тек жергілікті конфигурациядан (appsettings.Local.json / User Secrets)
        var teacherPassword = config["SeedDemo:TeacherPassword"];
        if (!string.IsNullOrWhiteSpace(teacherPassword))
        {
            var u = await EnsureUserAsync(users, teachers[0].Email, teacherPassword, teachers[0].FirstName, teachers[0].LastName, logger);
            if (u is not null)
            {
                teachers[0].UserId = u.Id;
                await db.SaveChangesAsync();
                await users.AddToRoleAsync(u, TeacherRole);
            }
        }

        var studentPassword = config["SeedDemo:StudentPassword"];
        if (!string.IsNullOrWhiteSpace(studentPassword))
        {
            const string email = "student@studentapp.kz";
            var student = await db.Students.FirstAsync(s => s.Id == 1);
            var u = await EnsureUserAsync(users, email, studentPassword, student.FirstName, student.LastName, logger);
            if (u is not null)
            {
                student.Email = email;
                student.UserId = u.Id;
                await db.SaveChangesAsync();
                await users.AddToRoleAsync(u, StudentRole);
            }
        }
        logger.LogInformation("Демо деректер қосылды.");
    }
}
