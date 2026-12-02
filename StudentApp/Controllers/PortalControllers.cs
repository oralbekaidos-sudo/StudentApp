using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;

namespace StudentApp.Controllers;

/// <summary>Хабарландырулар: Admin кез келген аудиторияға, оқытушы — тек өз топтарына жібереді.</summary>
[Authorize]
public class AnnouncementsController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly CurrentPerson _current;
    private readonly Lookups _lookups;
    private readonly UserManager<ApplicationUser> _users;

    public AnnouncementsController(AppDbContext db, CurrentPerson current, Lookups lookups, UserManager<ApplicationUser> users)
    {
        _db = db;
        _current = current;
        _lookups = lookups;
        _users = users;
    }

    public async Task<IActionResult> Index()
        => View(await VisibleQuery(_db, User, await _current.StudentAsync(User)).Take(100).ToListAsync());

    /// <summary>Пайдаланушыға арналған хабарландырулар (Dashboard та қолданады).</summary>
    public static IQueryable<Announcement> VisibleQuery(AppDbContext db, System.Security.Claims.ClaimsPrincipal user, Student? student)
    {
        var q = db.Announcements.AsNoTracking().Include(a => a.Author).Include(a => a.Group).Include(a => a.Faculty).AsQueryable();
        if (user.IsInRole(IdentitySeeder.AdminRole)) { /* барлығы */ }
        else if (user.IsInRole(IdentitySeeder.TeacherRole))
            q = q.Where(a => a.Audience == AnnouncementAudience.All || a.Audience == AnnouncementAudience.Teachers);
        else if (student is not null)
        {
            var groupId = student.GroupId;
            var course = student.Group?.Course;
            var facultyId = student.Group?.Specialty?.FacultyId;
            q = q.Where(a => a.Audience == AnnouncementAudience.All
                             || (a.Audience == AnnouncementAudience.Group && a.GroupId == groupId)
                             || (a.Audience == AnnouncementAudience.Course && a.Course == course)
                             || (a.Audience == AnnouncementAudience.Faculty && a.FacultyId == facultyId));
        }
        else
            q = q.Where(a => a.Audience == AnnouncementAudience.All);
        return q.OrderByDescending(a => a.CreatedAtUtc);
    }

    [Authorize(Roles = IdentitySeeder.AdminRole + "," + IdentitySeeder.TeacherRole)]
    public async Task<IActionResult> Create()
    {
        await FillAsync();
        return View(new Announcement { Audience = User.IsInRole(IdentitySeeder.AdminRole) ? AnnouncementAudience.All : AnnouncementAudience.Group });
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole + "," + IdentitySeeder.TeacherRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Announcement model, bool sendEmail, [FromServices] IAppEmailSender email)
    {
        var isAdmin = User.IsInRole(IdentitySeeder.AdminRole);
        // Мақсатты аудиторияға сәйкес емес өрістерді тазалау
        model.FacultyId = model.Audience == AnnouncementAudience.Faculty ? model.FacultyId : null;
        model.Course = model.Audience == AnnouncementAudience.Course ? model.Course : null;
        model.GroupId = model.Audience == AnnouncementAudience.Group ? model.GroupId : null;

        if (!Enum.IsDefined(model.Audience)) ModelState.AddModelError(nameof(model.Audience), T["Аудиторияны таңдаңыз"].Value);
        if (model.Audience == AnnouncementAudience.Faculty && model.FacultyId is null) ModelState.AddModelError(nameof(model.FacultyId), T["Факультетті таңдаңыз"].Value);
        if (model.Audience == AnnouncementAudience.Course && model.Course is not (>= 1 and <= 6)) ModelState.AddModelError(nameof(model.Course), T["Курсты таңдаңыз"].Value);
        if (model.Audience == AnnouncementAudience.Group && model.GroupId is null) ModelState.AddModelError(nameof(model.GroupId), T["Топты таңдаңыз"].Value);

        if (!isAdmin)
        {
            // Оқытушы тек өзі сабақ беретін топтарға жаза алады
            var teacher = await _current.TeacherAsync(User);
            var myGroups = teacher is null ? new List<int>()
                : await _db.TeachingAssignments.Where(a => a.TeacherId == teacher.Id).Select(a => a.GroupId).Distinct().ToListAsync();
            if (model.Audience != AnnouncementAudience.Group || model.GroupId is null || !myGroups.Contains(model.GroupId.Value))
                ModelState.AddModelError(nameof(model.GroupId), T["Оқытушы тек өзі сабақ беретін топқа хабарландыру жібере алады."].Value);
        }

        if (!ModelState.IsValid) { await FillAsync(); return View(model); }

        var announcement = new Announcement
        {
            Title = model.Title.Trim(), Body = model.Body.Trim(), Audience = model.Audience,
            FacultyId = model.FacultyId, Course = model.Course, GroupId = model.GroupId,
            AuthorId = _users.GetUserId(User), CreatedAtUtc = DateTime.UtcNow
        };
        _db.Announcements.Add(announcement);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Хабарландыру жарияланды."].Value;

        if (sendEmail)
        {
            var recipients = await RecipientsAsync(announcement);
            try
            {
                var body = $"<h3>{System.Net.WebUtility.HtmlEncode(announcement.Title)}</h3>" +
                           $"<p style=\"white-space:pre-line\">{System.Net.WebUtility.HtmlEncode(announcement.Body)}</p>";
                await email.SendBulkAsync(recipients, $"StudentApp: {announcement.Title}", body, HttpContext.RequestAborted);
                TempData["Message"] = T["Хабарландыру жарияланды және {0} адамға email арқылы жіберілді.", recipients.Count].Value;
            }
            catch (Exception ex) when (ex is System.Net.Mail.SmtpException or InvalidOperationException or IOException)
            {
                // Хабарландыру сайтта жарияланды; хат жіберілмесе, бұл туралы ескертеміз
                HttpContext.RequestServices.GetRequiredService<ILogger<AnnouncementsController>>()
                    .LogError(ex, "Хабарландыру хаттары жіберілмеді");
                TempData["Error"] = T["Хабарландыру жарияланды, бірақ email жіберілмеді (SMTP қатесі)."].Value;
            }
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole + "," + IdentitySeeder.TeacherRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var a = await _db.Announcements.FindAsync(id);
        if (a is null) return NotFound();
        if (!User.IsInRole(IdentitySeeder.AdminRole) && a.AuthorId != _users.GetUserId(User)) return Forbid();
        _db.Announcements.Remove(a);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Хабарландыру өшірілді."].Value;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Хабарландыру аудиториясына сәйкес, email-і расталған пайдаланушылар.</summary>
    private async Task<List<string>> RecipientsAsync(Announcement a)
    {
        var confirmed = _db.Users.Where(u => u.EmailConfirmed && u.Email != null);
        IQueryable<string?> emails = a.Audience switch
        {
            AnnouncementAudience.All => confirmed.Select(u => u.Email),
            AnnouncementAudience.Teachers => _db.Teachers.Where(t => t.User != null && t.User.EmailConfirmed).Select(t => t.User!.Email),
            AnnouncementAudience.Faculty => ActiveLinkedStudents().Where(s => s.Group!.Specialty!.FacultyId == a.FacultyId).Select(s => s.User!.Email),
            AnnouncementAudience.Course => ActiveLinkedStudents().Where(s => s.Group!.Course == a.Course).Select(s => s.User!.Email),
            _ => ActiveLinkedStudents().Where(s => s.GroupId == a.GroupId).Select(s => s.User!.Email),
        };
        return (await emails.Where(e => e != null).Distinct().ToListAsync()).Select(e => e!).ToList();
    }

    private IQueryable<Student> ActiveLinkedStudents()
        => _db.Students.Where(s => !s.IsArchived && s.User != null && s.User.EmailConfirmed);

    private async Task FillAsync()
    {
        if (User.IsInRole(IdentitySeeder.AdminRole))
        {
            ViewBag.Groups = await _lookups.GroupsAsync();
            ViewBag.Faculties = await _lookups.FacultiesAsync();
        }
        else
        {
            var teacher = await _current.TeacherAsync(User);
            var items = teacher is null ? new() : await _db.TeachingAssignments.Where(a => a.TeacherId == teacher.Id)
                .Select(a => new { a.GroupId, a.Group!.Name }).Distinct().OrderBy(x => x.Name).ToListAsync();
            ViewBag.Groups = new Microsoft.AspNetCore.Mvc.Rendering.SelectList(items, "GroupId", "Name");
        }
    }
}

/// <summary>Басты бет: рөлге қарай Admin статистикасы, оқытушының бүгінгі сабақтары немесе студент бетіне бағыттау.</summary>
[Authorize]
public class DashboardController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly CurrentPerson _current;
    private readonly ScheduleService _schedule;

    public DashboardController(AppDbContext db, CurrentPerson current, ScheduleService schedule)
    {
        _db = db;
        _current = current;
        _schedule = schedule;
    }

    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(IdentitySeeder.AdminRole)) return await AdminDashboard();
        if (User.IsInRole(IdentitySeeder.TeacherRole)) return await TeacherDashboard();
        return RedirectToAction("Index", "My");
    }

    private async Task<IActionResult> AdminDashboard()
    {
        var year = Lookups.CurrentAcademicYear();
        var m = new DashboardViewModel
        {
            ActiveStudents = await _db.Students.CountAsync(s => !s.IsArchived),
            ArchivedStudents = await _db.Students.CountAsync(s => s.IsArchived),
            Teachers = await _db.Teachers.CountAsync(),
            Groups = await _db.Groups.CountAsync(),
            Subjects = await _db.Subjects.CountAsync(),
            AcademicYear = year
        };

        // Әр жолақ басылатын: сәйкес сүзгімен студенттер тізіміне апарады
        m.StudentsByFaculty = (await _db.Students.Where(s => !s.IsArchived)
            .GroupBy(s => new { s.Group!.Specialty!.Faculty!.Id, s.Group.Specialty.Faculty.Name })
            .Select(g => new { g.Key.Id, g.Key.Name, Count = g.Count() }).ToListAsync())
            .OrderByDescending(x => x.Count)
            .Select(x => new ChartBar(x.Name, x.Count, Url.Action("Index", "Students", new { facultyId = x.Id }))).ToList();
        m.StudentsByCourse = (await _db.Students.Where(s => !s.IsArchived)
            .GroupBy(s => s.Group!.Course).Select(g => new { g.Key, Count = g.Count() }).ToListAsync())
            .OrderBy(x => x.Key)
            .Select(x => new ChartBar(T["{0} курс", x.Key].Value, x.Count, Url.Action("Index", "Students", new { course = x.Key }))).ToList();

        // Бағалар (ағымдағы оқу жылы) — GPA топтар бойынша
        var grades = await _db.Grades.AsNoTracking()
            .Where(g => g.TeachingAssignment!.AcademicYear == year && !g.Student!.IsArchived)
            .Select(g => new { g.StudentId, g.Student!.GroupId, GroupName = g.Student.Group!.Name, g.Rk1, g.Rk2, g.Exam, g.TeachingAssignment!.Subject!.Credits })
            .ToListAsync();
        var results = grades.Select(g => new { g.StudentId, g.GroupId, g.GroupName, Result = GradeCalculator.Calculate(g.Rk1, g.Rk2, g.Exam), g.Credits }).ToList();
        m.AverageGpa = GradeCalculator.Gpa(results.Select(r => (r.Result, r.Credits)));
        m.GpaByGroup = results.GroupBy(r => new { r.GroupId, r.GroupName })
            .Select(g => new ChartBar(g.Key.GroupName, GradeCalculator.Gpa(g.Select(r => (r.Result, r.Credits))) ?? 0,
                Url.Action("Index", "Students", new { groupId = g.Key.GroupId })))
            .Where(b => b.Value > 0).OrderByDescending(b => b.Value).ToList();
        m.FailingCount = results.Where(r => r.Result.Status is GradeStatus.NotAdmitted or GradeStatus.ExamFailed)
            .Select(r => r.StudentId).Distinct().Count();

        // Қатысу
        var att = await _db.Attendance.AsNoTracking()
            .Where(a => a.TeachingAssignment!.AcademicYear == year && !a.Student!.IsArchived)
            .Select(a => new { a.StudentId, a.Status, a.Student!.LastName, a.Student.FirstName, GroupName = a.Student.Group!.Name })
            .ToListAsync();
        m.AttendancePercent = att.Count == 0 ? null
            : Math.Round(100.0 * att.Count(a => a.Status != AttendanceStatus.Absent) / att.Count, 1);
        m.LowAttendance = att.GroupBy(a => new { a.StudentId, a.LastName, a.FirstName, a.GroupName })
            .Select(g => new LowAttendanceRow(g.Key.StudentId, $"{g.Key.LastName} {g.Key.FirstName}", g.Key.GroupName,
                Math.Round(100.0 * g.Count(x => x.Status == AttendanceStatus.Absent) / g.Count(), 1)))
            .Where(r => r.AbsentPercent >= 15).OrderByDescending(r => r.AbsentPercent).Take(10).ToList();

        m.Announcements = await AnnouncementsController.VisibleQuery(_db, User, null).Take(5).ToListAsync();
        return View("Admin", m);
    }

    private async Task<IActionResult> TeacherDashboard()
    {
        var teacher = await _current.TeacherAsync(User);
        if (teacher is null) return View("~/Views/Gradebook/NoTeacher.cshtml");
        var year = Lookups.CurrentAcademicYear();
        var semester = Lookups.CurrentSemester();
        var today = (int)DateTime.Today.DayOfWeek;

        ViewBag.Teacher = teacher;
        ViewBag.Today = (await _schedule.ForTeacherAsync(teacher.Id, year, semester)).Where(e => e.DayOfWeek == today).ToList();
        ViewBag.Assignments = await _db.TeachingAssignments.AsNoTracking().Include(a => a.Subject).Include(a => a.Group)
            .Where(a => a.TeacherId == teacher.Id && a.AcademicYear == year).OrderBy(a => a.Group!.Name).ToListAsync();
        ViewBag.Announcements = await AnnouncementsController.VisibleQuery(_db, User, null).Take(5).ToListAsync();
        return View("Teacher");
    }
}

public record ChartBar(string Label, double Value, string? Url = null);
public record LowAttendanceRow(int StudentId, string Name, string Group, double AbsentPercent);

public class DashboardViewModel
{
    public int ActiveStudents { get; set; }
    public int ArchivedStudents { get; set; }
    public int Teachers { get; set; }
    public int Groups { get; set; }
    public int Subjects { get; set; }
    public string AcademicYear { get; set; } = string.Empty;
    public double? AverageGpa { get; set; }
    public double? AttendancePercent { get; set; }
    public int FailingCount { get; set; }
    public List<ChartBar> StudentsByFaculty { get; set; } = new();
    public List<ChartBar> StudentsByCourse { get; set; } = new();
    public List<ChartBar> GpaByGroup { get; set; } = new();
    public List<LowAttendanceRow> LowAttendance { get; set; } = new();
    public List<Announcement> Announcements { get; set; } = new();
}

/// <summary>Студенттің жеке беті: бағалар, GPA, қатысу, кесте, хабарландырулар.</summary>
[Authorize]
public class MyController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly CurrentPerson _current;
    private readonly ScheduleService _schedule;

    public MyController(AppDbContext db, CurrentPerson current, ScheduleService schedule)
    {
        _db = db;
        _current = current;
        _schedule = schedule;
    }

    public async Task<IActionResult> Index()
    {
        var student = await _current.StudentAsync(User);
        if (student is null) return View("NotLinked");

        var grades = await _db.Grades.AsNoTracking()
            .Where(g => g.StudentId == student.Id)
            .Include(g => g.TeachingAssignment).ThenInclude(a => a!.Subject)
            .Include(g => g.TeachingAssignment).ThenInclude(a => a!.Teacher)
            .OrderByDescending(g => g.TeachingAssignment!.AcademicYear).ThenByDescending(g => g.TeachingAssignment!.Semester)
            .ToListAsync();
        var rows = grades.Select(g => new MyGradeRow(g, GradeCalculator.Calculate(g.Rk1, g.Rk2, g.Exam))).ToList();

        var att = await _db.Attendance.AsNoTracking().Where(a => a.StudentId == student.Id)
            .Select(a => new { a.TeachingAssignmentId, a.Status }).ToListAsync();
        var attBySubject = att.GroupBy(a => a.TeachingAssignmentId)
            .ToDictionary(g => g.Key, g => Math.Round(100.0 * g.Count(x => x.Status == AttendanceStatus.Absent) / g.Count(), 1));

        var year = Lookups.CurrentAcademicYear();
        var semester = Lookups.CurrentSemester();
        var today = (int)DateTime.Today.DayOfWeek;

        return View(new MyPageViewModel
        {
            Student = student,
            Grades = rows,
            Gpa = GradeCalculator.Gpa(rows.Select(r => (r.Result, r.Grade.TeachingAssignment!.Subject!.Credits))),
            AttendancePercent = att.Count == 0 ? null : Math.Round(100.0 * att.Count(a => a.Status != AttendanceStatus.Absent) / att.Count, 1),
            AbsentBySubject = attBySubject,
            Today = (await _schedule.ForGroupAsync(student.GroupId, year, semester)).Where(e => e.DayOfWeek == today).ToList(),
            Announcements = await AnnouncementsController.VisibleQuery(_db, User, student).Take(5).ToListAsync()
        });
    }
}

public record MyGradeRow(Grade Grade, GradeResult Result);

public class MyPageViewModel
{
    public Student Student { get; set; } = null!;
    public List<MyGradeRow> Grades { get; set; } = new();
    public double? Gpa { get; set; }
    public double? AttendancePercent { get; set; }
    public Dictionary<int, double> AbsentBySubject { get; set; } = new();
    public List<ScheduleEntry> Today { get; set; } = new();
    public List<Announcement> Announcements { get; set; } = new();
}

/// <summary>Өзгерістер журналы (кім, қашан, не өзгертті). Тек Admin.</summary>
[Authorize(Roles = IdentitySeeder.AdminRole)]
public class AuditController : LocalizedController
{
    private const int PageSize = 50;
    private readonly AppDbContext _db;
    public AuditController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? entity, string? user, int page = 1)
    {
        var q = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(entity)) q = q.Where(a => a.EntityType == entity);
        if (!string.IsNullOrWhiteSpace(user)) q = q.Where(a => a.UserName != null && a.UserName.Contains(user.Trim()));
        var total = await q.CountAsync();
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)PageSize)));
        ViewBag.Entities = await _db.AuditLogs.Select(a => a.EntityType).Distinct().OrderBy(e => e).ToListAsync();
        ViewBag.Entity = entity;
        ViewBag.User = user;
        ViewBag.Page = page;
        ViewBag.TotalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        return View(await q.OrderByDescending(a => a.Id).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync());
    }
}
