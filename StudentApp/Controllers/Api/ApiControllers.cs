using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;

namespace StudentApp.Controllers.Api;

// ---------- DTO-лар (API келісімшарты: domain модельдер тікелей шығарылмайды) ----------
public record TokenRequest(string Email, string Password, string? TwoFactorCode = null, string? RecoveryCode = null);
public record RefreshRequest(string RefreshToken);
public record MeDto(string Email, string FirstName, string LastName, IList<string> Roles, StudentDto? Student, int? TeacherId);
public record StudentDto(int Id, string FirstName, string LastName, string? Email, int GroupId, string? Group, int? Course,
                         string? Specialty, string? Faculty, string? AvatarUrl, bool IsArchived);
public record GradeDto(string Subject, int Credits, string AcademicYear, int Semester, int? Rk1, int? Rk2, int? Exam,
                       double? AdmissionRating, double? Final, string Letter, double? Points, string Status);
public record GradesDto(double? Gpa, IReadOnlyList<GradeDto> Items);
public record LessonDto(int DayOfWeek, string Day, string Start, string End, string Subject, string Group, string Teacher,
                        string Room, string Type);
public record GroupDto(int Id, string Name, int Course, string Specialty, string Faculty);
public record AnnouncementDto(int Id, string Title, string Body, string Audience, DateTime CreatedAtUtc, string? Author);
public record PagedDto<T>(int Page, int PageSize, int Total, IReadOnlyList<T> Items);

internal static class ApiMap
{
    public static StudentDto ToDto(this Student s) => new(s.Id, s.FirstName, s.LastName, s.Email, s.GroupId, s.Group?.Name,
        s.Group?.Course, s.Group?.Specialty?.Name, s.Group?.Specialty?.Faculty?.Name, s.ProfileImagePath, s.IsArchived);

    public static LessonDto ToDto(this ScheduleEntry e) => new(e.DayOfWeek, Lookups.DayNames[e.DayOfWeek],
        e.StartTime.ToString("HH:mm"), e.EndTime.ToString("HH:mm"), e.TeachingAssignment?.Subject?.Name ?? "",
        e.TeachingAssignment?.Group?.Name ?? "", e.TeachingAssignment?.Teacher?.FullName ?? "", e.Room, e.LessonType.ToString());
}

/// <summary>
/// Токен алу. Жауап: { tokenType, accessToken, expiresIn, refreshToken }.
/// Келесі сұраныстарда: Authorization: Bearer &lt;accessToken&gt;.
/// </summary>
[ApiController, Route("api/v1/auth"), EnableRateLimiting("auth")]
public class AuthApiController : LocalizedApiController
{
    private readonly SignInManager<ApplicationUser> _signIn;
    public AuthApiController(SignInManager<ApplicationUser> signIn) => _signIn = signIn;

    [HttpPost("token"), AllowAnonymous]
    public async Task<IActionResult> Token(TokenRequest request)
    {
        _signIn.AuthenticationScheme = IdentityConstants.BearerScheme; // cookie емес, токен береді
        var result = await _signIn.PasswordSignInAsync(request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.RequiresTwoFactor)
        {
            if (!string.IsNullOrEmpty(request.TwoFactorCode))
                result = await _signIn.TwoFactorAuthenticatorSignInAsync(request.TwoFactorCode, false, rememberClient: false);
            else if (!string.IsNullOrEmpty(request.RecoveryCode))
                result = await _signIn.TwoFactorRecoveryCodeSignInAsync(request.RecoveryCode);
        }

        if (!result.Succeeded)
        {
            var detail = result.RequiresTwoFactor ? T["Екі факторлы код қажет (twoFactorCode немесе recoveryCode)."].Value
                : result.IsLockedOut ? T["Аккаунт уақытша бұғатталды."].Value
                : result.IsNotAllowed ? T["Email расталмаған."].Value
                : T["Email немесе құпиясөз қате."].Value;
            return Problem(detail, statusCode: StatusCodes.Status401Unauthorized);
        }
        return new EmptyResult(); // SignIn токен жауабын өзі жазып қойды
    }

    [HttpPost("refresh"), AllowAnonymous]
    public async Task<IActionResult> Refresh(RefreshRequest request,
        [FromServices] IOptionsMonitor<BearerTokenOptions> options, [FromServices] TimeProvider time)
    {
        var protector = options.Get(IdentityConstants.BearerScheme).RefreshTokenProtector;
        var ticket = protector.Unprotect(request.RefreshToken);

        // Мерзімі өткен немесе security stamp өзгерген (құпиясөз ауыстырылған) токен қабылданбайды
        if (ticket?.Properties.ExpiresUtc is not { } expires || time.GetUtcNow() >= expires ||
            await _signIn.ValidateSecurityStampAsync(ticket.Principal) is not { } user)
            return Problem(T["Refresh токен жарамсыз."].Value, statusCode: StatusCodes.Status401Unauthorized);

        var principal = await _signIn.CreateUserPrincipalAsync(user);
        return SignIn(principal, IdentityConstants.BearerScheme);
    }
}

[ApiController, Route("api/v1/me"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
public class MeApiController : LocalizedApiController
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly CurrentPerson _current;
    private readonly ScheduleService _schedule;

    public MeApiController(AppDbContext db, UserManager<ApplicationUser> users, CurrentPerson current, ScheduleService schedule)
    {
        _db = db;
        _users = users;
        _current = current;
        _schedule = schedule;
    }

    [HttpGet]
    public async Task<ActionResult<MeDto>> Get()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Unauthorized();
        var student = await _current.StudentAsync(User);
        var teacher = await _current.TeacherAsync(User);
        return new MeDto(user.Email!, user.FirstName, user.LastName, await _users.GetRolesAsync(user), student?.ToDto(), teacher?.Id);
    }

    [HttpGet("grades")]
    public async Task<ActionResult<GradesDto>> Grades()
    {
        var student = await _current.StudentAsync(User);
        if (student is null) return NotFound(new ProblemDetails { Detail = T["Аккаунт студент жазбасына байланыспаған."].Value });

        var grades = await _db.Grades.AsNoTracking().Where(g => g.StudentId == student.Id)
            .Include(g => g.TeachingAssignment).ThenInclude(a => a!.Subject)
            .OrderByDescending(g => g.TeachingAssignment!.AcademicYear).ThenByDescending(g => g.TeachingAssignment!.Semester)
            .ToListAsync();
        var rows = grades.Select(g => (g, r: GradeCalculator.Calculate(g.Rk1, g.Rk2, g.Exam))).ToList();
        var items = rows.Select(x => new GradeDto(x.g.TeachingAssignment!.Subject!.Name, x.g.TeachingAssignment.Subject.Credits,
            x.g.TeachingAssignment.AcademicYear, x.g.TeachingAssignment.Semester, x.g.Rk1, x.g.Rk2, x.g.Exam,
            x.r.AdmissionRating, x.r.Final, x.r.Letter, x.r.Points, x.r.Status.ToString())).ToList();
        return new GradesDto(GradeCalculator.Gpa(rows.Select(x => (x.r, x.g.TeachingAssignment!.Subject!.Credits))), items);
    }

    [HttpGet("schedule")]
    public async Task<ActionResult<IEnumerable<LessonDto>>> Schedule()
    {
        var (year, sem) = (Lookups.CurrentAcademicYear(), Lookups.CurrentSemester());
        var teacher = await _current.TeacherAsync(User);
        if (teacher is not null) return (await _schedule.ForTeacherAsync(teacher.Id, year, sem)).Select(e => e.ToDto()).ToList();
        var student = await _current.StudentAsync(User);
        if (student is not null) return (await _schedule.ForGroupAsync(student.GroupId, year, sem)).Select(e => e.ToDto()).ToList();
        return NotFound(new ProblemDetails { Detail = T["Аккаунт студент немесе оқытушы жазбасына байланыспаған."].Value });
    }

    [HttpGet("announcements")]
    public async Task<IEnumerable<AnnouncementDto>> Announcements()
    {
        var student = await _current.StudentAsync(User);
        var list = await AnnouncementsController.VisibleQuery(_db, User, student).Take(50).ToListAsync();
        return list.Select(a => new AnnouncementDto(a.Id, a.Title, a.Body, a.Audience.ToString(), a.CreatedAtUtc,
            a.Author is null ? null : $"{a.Author.LastName} {a.Author.FirstName}"));
    }
}

[ApiController, Route("api/v1/students"),
 Authorize(AuthenticationSchemes = "Identity.Bearer", Roles = IdentitySeeder.AdminRole + "," + IdentitySeeder.TeacherRole)]
public class StudentsApiController : LocalizedApiController
{
    private readonly AppDbContext _db;
    public StudentsApiController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<PagedDto<StudentDto>> List(string? search, int? groupId, bool archived = false, int page = 1, int pageSize = 20)
    {
        pageSize = Math.Clamp(pageSize, 1, 100);
        if (!User.IsInRole(IdentitySeeder.AdminRole)) archived = false;
        var q = _db.Students.AsNoTracking().Where(s => s.IsArchived == archived);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            q = q.Where(s => s.SearchIndex.Contains(term));
        }
        if (groupId is not null) q = q.Where(s => s.GroupId == groupId);
        var total = await q.CountAsync();
        page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / (double)pageSize)));
        var items = await q.Include(s => s.Group).ThenInclude(g => g!.Specialty).ThenInclude(sp => sp!.Faculty)
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ThenBy(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedDto<StudentDto>(page, pageSize, total, items.Select(s => s.ToDto()).ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<StudentDto>> Get(int id)
    {
        var s = await _db.Students.AsNoTracking()
            .Include(x => x.Group).ThenInclude(g => g!.Specialty).ThenInclude(sp => sp!.Faculty)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (s is null || (s.IsArchived && !User.IsInRole(IdentitySeeder.AdminRole))) return NotFound();
        return s.ToDto();
    }
}

[ApiController, Route("api/v1/groups"), Authorize(AuthenticationSchemes = "Identity.Bearer")]
public class GroupsApiController : LocalizedApiController
{
    private readonly AppDbContext _db;
    private readonly ScheduleService _schedule;

    public GroupsApiController(AppDbContext db, ScheduleService schedule)
    {
        _db = db;
        _schedule = schedule;
    }

    [HttpGet]
    public async Task<IEnumerable<GroupDto>> List()
        => await _db.Groups.AsNoTracking().OrderBy(g => g.Name)
            .Select(g => new GroupDto(g.Id, g.Name, g.Course, g.Specialty!.Name, g.Specialty.Faculty!.Name)).ToListAsync();

    [HttpGet("{id:int}/schedule")]
    public async Task<ActionResult<IEnumerable<LessonDto>>> Schedule(int id, string? year, int? semester)
    {
        if (!await _db.Groups.AnyAsync(g => g.Id == id)) return NotFound();
        var entries = await _schedule.ForGroupAsync(id, year ?? Lookups.CurrentAcademicYear(), semester ?? Lookups.CurrentSemester());
        return entries.Select(e => e.ToDto()).ToList();
    }
}
