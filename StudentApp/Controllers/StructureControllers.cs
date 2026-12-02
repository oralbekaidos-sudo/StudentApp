using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;

namespace StudentApp.Controllers;

// Университет құрылымы: Факультет → Мамандық → Топ, және Пәндер. Барлығы тек Admin.

[Authorize(Roles = IdentitySeeder.AdminRole)]
public class FacultiesController : LocalizedController
{
    private readonly AppDbContext _db;
    public FacultiesController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        ViewBag.Counts = await _db.Students.Where(s => !s.IsArchived)
            .GroupBy(s => s.Group!.Specialty!.FacultyId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        return View(await _db.Faculties.AsNoTracking().Include(f => f.Specialties).OrderBy(f => f.Name).ToListAsync());
    }

    public IActionResult Create() => View("Form", new Faculty());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Faculty model)
    {
        await ValidateUniqueAsync(model);
        if (!ModelState.IsValid) return View("Form", model);
        _db.Faculties.Add(new Faculty { Name = model.Name.Trim(), ShortName = model.ShortName?.Trim() });
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» қосылды.", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var f = await _db.Faculties.FindAsync(id);
        return f is null ? NotFound() : View("Form", f);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Faculty model)
    {
        var f = await _db.Faculties.FindAsync(id);
        if (f is null) return NotFound();
        model.Id = id;
        await ValidateUniqueAsync(model);
        if (!ModelState.IsValid) return View("Form", model);
        f.Name = model.Name.Trim();
        f.ShortName = model.ShortName?.Trim();
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Сақталды."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var f = await _db.Faculties.FindAsync(id);
        if (f is null) return NotFound();
        if (await _db.Specialties.AnyAsync(s => s.FacultyId == id))
        {
            TempData["Error"] = T["«{0}» факультетінде мамандықтар бар — алдымен оларды өшіріңіз немесе басқа факультетке ауыстырыңыз.", f.Name].Value;
            return RedirectToAction(nameof(Index));
        }
        _db.Faculties.Remove(f);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» өшірілді.", f.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateUniqueAsync(Faculty m)
    {
        var name = m.Name?.Trim() ?? "";
        if (await _db.Faculties.AnyAsync(f => f.Id != m.Id && f.Name == name))
            ModelState.AddModelError(nameof(m.Name), T["Мұндай факультет бар"].Value);
    }
}

[Authorize(Roles = IdentitySeeder.AdminRole)]
public class SpecialtiesController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly Lookups _lookups;

    public SpecialtiesController(AppDbContext db, Lookups lookups)
    {
        _db = db;
        _lookups = lookups;
    }

    public async Task<IActionResult> Index(int? facultyId)
    {
        var q = _db.Specialties.AsNoTracking().Include(s => s.Faculty).Include(s => s.Groups).AsQueryable();
        if (facultyId is not null) q = q.Where(s => s.FacultyId == facultyId);
        ViewBag.Faculties = await _lookups.FacultiesAsync(facultyId);
        ViewBag.FacultyId = facultyId;
        return View(await q.OrderBy(s => s.Faculty!.Name).ThenBy(s => s.Name).ToListAsync());
    }

    public async Task<IActionResult> Create(int? facultyId)
    {
        ViewBag.Faculties = await _lookups.FacultiesAsync(facultyId);
        return View("Form", new Specialty { FacultyId = facultyId ?? 0 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Specialty model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Faculties = await _lookups.FacultiesAsync(model.FacultyId);
            return View("Form", model);
        }
        _db.Specialties.Add(new Specialty { Name = model.Name.Trim(), Code = model.Code?.Trim(), FacultyId = model.FacultyId });
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» қосылды.", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var s = await _db.Specialties.FindAsync(id);
        if (s is null) return NotFound();
        ViewBag.Faculties = await _lookups.FacultiesAsync(s.FacultyId);
        return View("Form", s);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Specialty model)
    {
        var s = await _db.Specialties.FindAsync(id);
        if (s is null) return NotFound();
        model.Id = id;
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Faculties = await _lookups.FacultiesAsync(model.FacultyId);
            return View("Form", model);
        }
        var renamed = s.Name != model.Name.Trim();
        s.Name = model.Name.Trim();
        s.Code = model.Code?.Trim();
        s.FacultyId = model.FacultyId;
        await _db.SaveChangesAsync();
        if (renamed) // студенттерді жаңа мамандық атауымен іздеуге болатындай
            await _db.RebuildSearchIndexAsync(await _db.Groups.Where(g => g.SpecialtyId == id).Select(g => g.Id).ToListAsync());
        TempData["Message"] = T["Сақталды."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await _db.Specialties.FindAsync(id);
        if (s is null) return NotFound();
        if (await _db.Groups.AnyAsync(g => g.SpecialtyId == id))
        {
            TempData["Error"] = T["«{0}» мамандығында топтар бар — алдымен оларды өшіріңіз.", s.Name].Value;
            return RedirectToAction(nameof(Index));
        }
        _db.Specialties.Remove(s);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» өшірілді.", s.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(Specialty m)
    {
        var name = m.Name?.Trim() ?? "";
        if (await _db.Specialties.AnyAsync(s => s.Id != m.Id && s.Name == name))
            ModelState.AddModelError(nameof(m.Name), T["Мұндай мамандық бар"].Value);
        if (!await _db.Faculties.AnyAsync(f => f.Id == m.FacultyId))
            ModelState.AddModelError(nameof(m.FacultyId), T["Факультетті таңдаңыз"].Value);
    }
}

[Authorize(Roles = IdentitySeeder.AdminRole)]
public class GroupsController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly Lookups _lookups;

    public GroupsController(AppDbContext db, Lookups lookups)
    {
        _db = db;
        _lookups = lookups;
    }

    public async Task<IActionResult> Index(int? specialtyId, int? course)
    {
        var q = _db.Groups.AsNoTracking().Include(g => g.Specialty).ThenInclude(s => s!.Faculty).AsQueryable();
        if (specialtyId is not null) q = q.Where(g => g.SpecialtyId == specialtyId);
        if (course is not null) q = q.Where(g => g.Course == course);
        ViewBag.Counts = await _db.Students.Where(s => !s.IsArchived).GroupBy(s => s.GroupId)
            .Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        ViewBag.Specialties = await _lookups.SpecialtiesAsync(specialtyId);
        ViewBag.SpecialtyId = specialtyId;
        ViewBag.Course = course;
        return View(await q.OrderBy(g => g.Course).ThenBy(g => g.Name).ToListAsync());
    }

    public async Task<IActionResult> Create(int? specialtyId)
    {
        ViewBag.Specialties = await _lookups.SpecialtiesAsync(specialtyId);
        return View("Form", new StudyGroup { SpecialtyId = specialtyId ?? 0 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(StudyGroup model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Specialties = await _lookups.SpecialtiesAsync(model.SpecialtyId);
            return View("Form", model);
        }
        _db.Groups.Add(new StudyGroup { Name = model.Name.Trim().ToUpperInvariant(), Course = model.Course, SpecialtyId = model.SpecialtyId });
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» тобы қосылды.", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var g = await _db.Groups.FindAsync(id);
        if (g is null) return NotFound();
        ViewBag.Specialties = await _lookups.SpecialtiesAsync(g.SpecialtyId);
        return View("Form", g);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, StudyGroup model)
    {
        var g = await _db.Groups.FindAsync(id);
        if (g is null) return NotFound();
        model.Id = id;
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Specialties = await _lookups.SpecialtiesAsync(model.SpecialtyId);
            return View("Form", model);
        }
        g.Name = model.Name.Trim().ToUpperInvariant();
        g.Course = model.Course;
        g.SpecialtyId = model.SpecialtyId;
        await _db.SaveChangesAsync();
        await _db.RebuildSearchIndexAsync(new[] { id });
        TempData["Message"] = T["Сақталды."].Value;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Жаңа оқу жылы: барлық топтың курсы +1. Соңғы курстан асқан топтар өзгермейді (бітірушілер).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> PromoteAll(int maxCourse = 4)
    {
        var groups = await _db.Groups.Where(g => g.Course < maxCourse).ToListAsync();
        foreach (var g in groups) g.Course++;
        await _db.SaveChangesAsync();
        TempData["Message"] = T["{0} топ келесі курсқа көшірілді. {1}-курс топтарын бітірушілер ретінде мұрағатқа жіберуді ұмытпаңыз.", groups.Count, maxCourse].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var g = await _db.Groups.FindAsync(id);
        if (g is null) return NotFound();
        if (await _db.Students.AnyAsync(s => s.GroupId == id) || await _db.TeachingAssignments.AnyAsync(a => a.GroupId == id))
        {
            TempData["Error"] = T["«{0}» тобында студенттер немесе пәндер бар — өшіруге болмайды.", g.Name].Value;
            return RedirectToAction(nameof(Index));
        }
        _db.Groups.Remove(g);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» өшірілді.", g.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateAsync(StudyGroup m)
    {
        var name = m.Name?.Trim().ToUpperInvariant() ?? "";
        if (await _db.Groups.AnyAsync(g => g.Id != m.Id && g.Name == name))
            ModelState.AddModelError(nameof(m.Name), T["Мұндай топ бар"].Value);
        if (!await _db.Specialties.AnyAsync(s => s.Id == m.SpecialtyId))
            ModelState.AddModelError(nameof(m.SpecialtyId), T["Мамандықты таңдаңыз"].Value);
    }
}

[Authorize(Roles = IdentitySeeder.AdminRole)]
public class SubjectsController : LocalizedController
{
    private readonly AppDbContext _db;
    public SubjectsController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
        => View(await _db.Subjects.AsNoTracking().OrderBy(s => s.Name).ToListAsync());

    public IActionResult Create() => View("Form", new Subject());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Subject model)
    {
        if (!ModelState.IsValid) return View("Form", model);
        _db.Subjects.Add(new Subject { Name = model.Name.Trim(), Code = model.Code?.Trim(), Credits = model.Credits });
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» пәні қосылды.", model.Name].Value;
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var s = await _db.Subjects.FindAsync(id);
        return s is null ? NotFound() : View("Form", s);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Subject model)
    {
        var s = await _db.Subjects.FindAsync(id);
        if (s is null) return NotFound();
        model.Id = id;
        if (!ModelState.IsValid) return View("Form", model);
        s.Name = model.Name.Trim();
        s.Code = model.Code?.Trim();
        s.Credits = model.Credits;
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Сақталды."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await _db.Subjects.FindAsync(id);
        if (s is null) return NotFound();
        if (await _db.TeachingAssignments.AnyAsync(a => a.SubjectId == id))
        {
            TempData["Error"] = T["«{0}» пәні топтарға тағайындалған — өшіруге болмайды.", s.Name].Value;
            return RedirectToAction(nameof(Index));
        }
        _db.Subjects.Remove(s);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» өшірілді.", s.Name].Value;
        return RedirectToAction(nameof(Index));
    }
}
