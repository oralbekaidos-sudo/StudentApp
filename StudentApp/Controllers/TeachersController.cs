using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;

namespace StudentApp.Controllers;

[Authorize(Roles = IdentitySeeder.AdminRole)]
public class TeachersController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly Lookups _lookups;
    private readonly AccountInviter _inviter;

    public TeachersController(AppDbContext db, Lookups lookups, AccountInviter inviter)
    {
        _db = db;
        _lookups = lookups;
        _inviter = inviter;
    }

    public async Task<IActionResult> Index()
        => View(await _db.Teachers.AsNoTracking().Include(t => t.Faculty)
            .Include(t => t.Assignments).ThenInclude(a => a.Subject)
            .Include(t => t.Assignments).ThenInclude(a => a.Group)
            .OrderBy(t => t.LastName).ThenBy(t => t.FirstName).ToListAsync());

    public async Task<IActionResult> Create()
    {
        ViewBag.Faculties = await _lookups.FacultiesAsync();
        return View("Form", new Teacher());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Teacher model, bool sendInvite)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Faculties = await _lookups.FacultiesAsync(model.FacultyId);
            return View("Form", model);
        }
        var t = new Teacher();
        Apply(model, t);
        _db.Teachers.Add(t);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» қосылды.", t.FullName].Value;
        if (sendInvite) return await Invite(t.Id);
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var t = await _db.Teachers.FindAsync(id);
        if (t is null) return NotFound();
        ViewBag.Faculties = await _lookups.FacultiesAsync(t.FacultyId);
        return View("Form", t);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Teacher model)
    {
        var t = await _db.Teachers.FindAsync(id);
        if (t is null) return NotFound();
        model.Id = id;
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Faculties = await _lookups.FacultiesAsync(model.FacultyId);
            return View("Form", model);
        }
        if (t.UserId is not null && !string.Equals(t.Email, model.Email.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.Email), T["Аккаунт байланысқан — email-ді оқытушы өз профилінде өзгертуі керек."].Value);
            ViewBag.Faculties = await _lookups.FacultiesAsync(model.FacultyId);
            return View("Form", model);
        }
        Apply(model, t);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Сақталды."].Value;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Оқытушыға аккаунт ашып, құпиясөз орнату сілтемесін жіберу.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(int id)
    {
        var t = await _db.Teachers.FindAsync(id);
        if (t is null) return NotFound();
        var (user, error) = await _inviter.InviteAsync(t.Email, t.FirstName, t.LastName, IdentitySeeder.TeacherRole, Url, Request.Scheme);
        if (user is null)
        {
            TempData["Error"] = T["Шақыру жіберілмеді: {0}", error ?? ""].Value;
            return RedirectToAction(nameof(Index));
        }
        // Admin енгізген email — сенімді, сондықтан аккаунт бірден байланыстырылады
        if (t.UserId is null && !await _db.Teachers.AnyAsync(x => x.UserId == user.Id))
        {
            t.UserId = user.Id;
            await _db.SaveChangesAsync();
        }
        TempData["Message"] = T["{0} адресіне шақыру жіберілді.", t.Email].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await _db.Teachers.FindAsync(id);
        if (t is null) return NotFound();
        if (await _db.TeachingAssignments.AnyAsync(a => a.TeacherId == id))
        {
            TempData["Error"] = T["«{0}» пәндерге тағайындалған — алдымен пәндерді басқа оқытушыға беріңіз.", t.FullName].Value;
            return RedirectToAction(nameof(Index));
        }
        _db.Teachers.Remove(t);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» өшірілді. (Аккаунты болса, ол сақталады.)", t.FullName].Value;
        return RedirectToAction(nameof(Index));
    }

    private static void Apply(Teacher src, Teacher dst)
    {
        dst.FirstName = src.FirstName.Trim();
        dst.LastName = src.LastName.Trim();
        dst.Position = src.Position?.Trim();
        dst.Email = src.Email.Trim();
        dst.FacultyId = src.FacultyId;
    }

    private async Task ValidateAsync(Teacher m)
    {
        var email = m.Email?.Trim().ToUpper() ?? "";
        if (await _db.Teachers.AnyAsync(t => t.Id != m.Id && t.Email.ToUpper() == email))
            ModelState.AddModelError(nameof(m.Email), T["Бұл email басқа оқытушыға тіркелген"].Value);
    }
}

[Authorize(Roles = IdentitySeeder.AdminRole)]
public class AssignmentsController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly Lookups _lookups;

    public AssignmentsController(AppDbContext db, Lookups lookups)
    {
        _db = db;
        _lookups = lookups;
    }

    public async Task<IActionResult> Index(string? year, int? semester, int? groupId, int? teacherId)
    {
        year ??= Lookups.CurrentAcademicYear();
        var q = _db.TeachingAssignments.AsNoTracking()
            .Include(a => a.Subject).Include(a => a.Group).Include(a => a.Teacher)
            .Where(a => a.AcademicYear == year);
        if (semester is not null) q = q.Where(a => a.Semester == semester);
        if (groupId is not null) q = q.Where(a => a.GroupId == groupId);
        if (teacherId is not null) q = q.Where(a => a.TeacherId == teacherId);

        ViewBag.Year = year;
        ViewBag.Semester = semester;
        ViewBag.Years = await _db.TeachingAssignments.Select(a => a.AcademicYear).Distinct().OrderByDescending(y => y).ToListAsync();
        ViewBag.Groups = await _lookups.GroupsAsync(groupId);
        ViewBag.Teachers = await _lookups.TeachersAsync(teacherId);
        return View(await q.OrderBy(a => a.Group!.Name).ThenBy(a => a.Semester).ThenBy(a => a.Subject!.Name).ToListAsync());
    }

    public async Task<IActionResult> Create(int? groupId)
    {
        await FillListsAsync();
        return View("Form", new TeachingAssignment
        {
            GroupId = groupId ?? 0, AcademicYear = Lookups.CurrentAcademicYear(), Semester = Lookups.CurrentSemester()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TeachingAssignment model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid) { await FillListsAsync(); return View("Form", model); }
        _db.TeachingAssignments.Add(new TeachingAssignment
        {
            SubjectId = model.SubjectId, GroupId = model.GroupId, TeacherId = model.TeacherId,
            AcademicYear = model.AcademicYear, Semester = model.Semester
        });
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Пән тағайындалды."].Value;
        return RedirectToAction(nameof(Index), new { year = model.AcademicYear });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var a = await _db.TeachingAssignments.FindAsync(id);
        if (a is null) return NotFound();
        await FillListsAsync();
        return View("Form", a);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, TeachingAssignment model)
    {
        var a = await _db.TeachingAssignments.FindAsync(id);
        if (a is null) return NotFound();
        model.Id = id;
        await ValidateAsync(model);
        if (!ModelState.IsValid) { await FillListsAsync(); return View("Form", model); }

        // Топ ауысса, бағалар мен қатысу басқа топтың студенттеріне қатысты болып қалады — рұқсат етілмейді
        if (a.GroupId != model.GroupId && await _db.Grades.AnyAsync(g => g.TeachingAssignmentId == id))
        {
            ModelState.AddModelError(nameof(model.GroupId), T["Бағалар қойылған — топты өзгертуге болмайды. Жаңа тағайындау жасаңыз."].Value);
            await FillListsAsync();
            return View("Form", model);
        }
        a.SubjectId = model.SubjectId;
        a.GroupId = model.GroupId;
        a.TeacherId = model.TeacherId;
        a.AcademicYear = model.AcademicYear;
        a.Semester = model.Semester;
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Сақталды."].Value;
        return RedirectToAction(nameof(Index), new { year = a.AcademicYear });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var a = await _db.TeachingAssignments.FindAsync(id);
        if (a is null) return NotFound();
        if (await _db.Grades.AnyAsync(g => g.TeachingAssignmentId == id) || await _db.Attendance.AnyAsync(x => x.TeachingAssignmentId == id))
        {
            TempData["Error"] = T["Бұл пән бойынша бағалар/қатысу бар — өшіру деректерді жоғалтады, сондықтан рұқсат етілмейді."].Value;
            return RedirectToAction(nameof(Index), new { year = a.AcademicYear });
        }
        _db.TeachingAssignments.Remove(a); // сабақ кестесі каскадпен өшеді
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Тағайындау өшірілді."].Value;
        return RedirectToAction(nameof(Index), new { year = a.AcademicYear });
    }

    private async Task FillListsAsync()
    {
        ViewBag.Subjects = await _lookups.SubjectsAsync();
        ViewBag.Groups = await _lookups.GroupsAsync();
        ViewBag.Teachers = await _lookups.TeachersAsync();
    }

    private async Task ValidateAsync(TeachingAssignment m)
    {
        if (!await _db.Subjects.AnyAsync(s => s.Id == m.SubjectId)) ModelState.AddModelError(nameof(m.SubjectId), T["Пәнді таңдаңыз"].Value);
        if (!await _db.Groups.AnyAsync(g => g.Id == m.GroupId)) ModelState.AddModelError(nameof(m.GroupId), T["Топты таңдаңыз"].Value);
        if (!await _db.Teachers.AnyAsync(t => t.Id == m.TeacherId)) ModelState.AddModelError(nameof(m.TeacherId), T["Оқытушыны таңдаңыз"].Value);
        if (m.AcademicYear is { Length: 9 } y && int.TryParse(y[..4], out var a) && int.TryParse(y[5..], out var b) && b != a + 1)
            ModelState.AddModelError(nameof(m.AcademicYear), T["Оқу жылы қатар жылдар болуы керек (мысалы, 2026-2027)"].Value);
        if (await _db.TeachingAssignments.AnyAsync(x => x.Id != m.Id && x.SubjectId == m.SubjectId && x.GroupId == m.GroupId
                                                       && x.AcademicYear == m.AcademicYear && x.Semester == m.Semester))
            ModelState.AddModelError(string.Empty, T["Бұл пән осы топқа осы семестрде бұрыннан тағайындалған."].Value);
    }
}
