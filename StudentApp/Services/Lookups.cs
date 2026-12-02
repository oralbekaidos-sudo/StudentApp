using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;

namespace StudentApp.Services;

/// <summary>Формалардағы ашылмалы тізімдер (select) үшін деректер.</summary>
public class Lookups
{
    private readonly AppDbContext _db;
    private readonly Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? _t;

    public Lookups(AppDbContext db, Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? t = null)
    {
        _db = db;
        _t = t;
    }

    // Аударма: localizer болмаса (unit-тест), қазақша мәтін форматталып қайтарылады
    private string Tr(string key, params object[] args)
        => _t is null ? string.Format(key, args) : _t[key, args].Value;


    public async Task<SelectList> FacultiesAsync(int? selected = null)
        => new(await _db.Faculties.AsNoTracking().OrderBy(f => f.Name).ToListAsync(), nameof(Faculty.Id), nameof(Faculty.Name), selected);

    public async Task<SelectList> SpecialtiesAsync(int? selected = null, int? facultyId = null)
    {
        var q = _db.Specialties.AsNoTracking();
        if (facultyId is not null) q = q.Where(s => s.FacultyId == facultyId);
        return new(await q.OrderBy(s => s.Name).ToListAsync(), nameof(Specialty.Id), nameof(Specialty.Name), selected);
    }

    public async Task<SelectList> GroupsAsync(int? selected = null, int? specialtyId = null)
    {
        var q = _db.Groups.AsNoTracking();
        if (specialtyId is not null) q = q.Where(g => g.SpecialtyId == specialtyId);
        var raw = await q.OrderBy(g => g.Name).Select(g => new { g.Id, g.Name, g.Course }).ToListAsync();
        var items = raw.Select(g => new { g.Id, Text = $"{g.Name} ({Tr("{0} курс", g.Course)})" });
        return new(items, "Id", "Text", selected);
    }

    public async Task<SelectList> TeachersAsync(int? selected = null)
    {
        var items = await _db.Teachers.AsNoTracking().OrderBy(t => t.LastName).ThenBy(t => t.FirstName)
            .Select(t => new { t.Id, Text = t.LastName + " " + t.FirstName }).ToListAsync();
        return new(items, "Id", "Text", selected);
    }

    public async Task<SelectList> SubjectsAsync(int? selected = null)
        => new(await _db.Subjects.AsNoTracking().OrderBy(s => s.Name).ToListAsync(), nameof(Subject.Id), nameof(Subject.Name), selected);

    public async Task<SelectList> AssignmentsAsync(int? selected = null)
    {
        var items = await _db.TeachingAssignments.AsNoTracking()
            .OrderBy(a => a.Group!.Name).ThenBy(a => a.Subject!.Name)
            .Select(a => new
            {
                a.Id,
                Text = a.Subject!.Name + " · " + a.Group!.Name + " · " + a.Teacher!.LastName + " · " + a.AcademicYear + "/" + a.Semester
            }).ToListAsync();
        return new(items, "Id", "Text", selected);
    }

    /// <param name="format">Аударылған үлгі, мысалы "{0} курс" / "{0} course"</param>
    public static IEnumerable<SelectListItem> Courses(int? selected = null, string format = "{0} курс")
        => Enumerable.Range(1, 6).Select(c => new SelectListItem(string.Format(format, c), c.ToString(), c == selected));

    public static readonly string[] DayNames = { "", "Дүйсенбі", "Сейсенбі", "Сәрсенбі", "Бейсенбі", "Жұма", "Сенбі" };

    public static IEnumerable<SelectListItem> Days(int? selected = null, Func<string, string>? translate = null)
        => Enumerable.Range(1, 6).Select(d => new SelectListItem(translate is null ? DayNames[d] : translate(DayNames[d]), d.ToString(), d == selected));

    /// <summary>Ағымдағы оқу жылы: қыркүйектен бастап жаңа жыл басталады (мысалы, 2026-2027).</summary>
    public static string CurrentAcademicYear(DateTime? now = null)
    {
        var d = now ?? DateTime.Today;
        var start = d.Month >= 9 ? d.Year : d.Year - 1;
        return $"{start}-{start + 1}";
    }

    public static int CurrentSemester(DateTime? now = null)
    {
        var m = (now ?? DateTime.Today).Month;
        return m >= 9 || m == 1 ? 1 : 2;
    }
}

/// <summary>Кірген пайдаланушыға сәйкес Teacher / Student жазбасын табады.</summary>
public class CurrentPerson
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public CurrentPerson(AppDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    public Task<Teacher?> TeacherAsync(ClaimsPrincipal user)
    {
        var id = _users.GetUserId(user);
        return id is null ? Task.FromResult<Teacher?>(null) : _db.Teachers.FirstOrDefaultAsync(t => t.UserId == id);
    }

    public Task<Student?> StudentAsync(ClaimsPrincipal user)
    {
        var id = _users.GetUserId(user);
        return id is null
            ? Task.FromResult<Student?>(null)
            : _db.Students.Include(s => s.Group).ThenInclude(g => g!.Specialty).ThenInclude(sp => sp!.Faculty)
                .FirstOrDefaultAsync(s => s.UserId == id);
    }

    /// <summary>Оқытушы осы тағайындауға (пән/топ) қол жеткізе ала ма? Admin — барлығына.</summary>
    public async Task<bool> CanManageAssignmentAsync(ClaimsPrincipal user, int assignmentId)
    {
        if (user.IsInRole(IdentitySeeder.AdminRole)) return true;
        if (!user.IsInRole(IdentitySeeder.TeacherRole)) return false;
        var teacher = await TeacherAsync(user);
        return teacher is not null &&
               await _db.TeachingAssignments.AnyAsync(a => a.Id == assignmentId && a.TeacherId == teacher.Id);
    }
}
