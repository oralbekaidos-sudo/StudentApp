using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;
using StudentApp.ViewModels;

namespace StudentApp.Controllers;

[Authorize] // бүкіл контроллер: тек жүйеге кірген пайдаланушылар
public class StudentsController : LocalizedController
{
    public const int PageSize = 5;
    private const long FormLimit = 5 * 1024 * 1024; // сұраныс шегі; 2 МБ ережесін AvatarStorage тексереді
    private const long ImportLimit = 5 * 1024 * 1024;

    private readonly AppDbContext _db;
    private readonly IAvatarStorage _avatars;
    private readonly Lookups _lookups;
    private readonly CurrentPerson _current;
    private readonly ILogger<StudentsController> _logger;

    public StudentsController(AppDbContext db, IAvatarStorage avatars, Lookups lookups, CurrentPerson current,
                              ILogger<StudentsController> logger)
    {
        _db = db;
        _avatars = avatars;
        _lookups = lookups;
        _current = current;
        _logger = logger;
    }

    // GET /Students?searchString=...&groupId=1&sort=group&pageNumber=2 — Admin, Teacher, Student көреді
    public async Task<IActionResult> Index([FromQuery] StudentListFilter filter)
    {
        // Мұрағатты тек Admin көреді
        if (!User.IsInRole(IdentitySeeder.AdminRole)) filter.Archived = false;
        filter.SearchString = string.IsNullOrWhiteSpace(filter.SearchString) ? null : filter.SearchString.Trim();

        var query = ApplyFilter(_db.Students.AsNoTracking(), filter);

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        filter.PageNumber = Math.Clamp(filter.PageNumber, 1, totalPages); // 1-ден кем емес, соңғы беттен артық емес

        var items = await ApplySort(query, filter.Sort)
            .Include(s => s.Group).ThenInclude(g => g!.Specialty)
            .Skip((filter.PageNumber - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new StudentListViewModel
        {
            Items = items,
            Filter = filter,
            PageNumber = filter.PageNumber,
            PageSize = PageSize,
            TotalCount = totalCount,
            Faculties = await _lookups.FacultiesAsync(filter.FacultyId),
            Specialties = await _lookups.SpecialtiesAsync(filter.SpecialtyId, filter.FacultyId),
            Groups = await _lookups.GroupsAsync(filter.GroupId, filter.SpecialtyId)
        });
    }

    private static IQueryable<Student> ApplyFilter(IQueryable<Student> query, StudentListFilter f)
    {
        query = query.Where(s => s.IsArchived == f.Archived);
        if (f.SearchString is not null)
        {
            var term = f.SearchString.ToLowerInvariant();
            // SearchIndex = аты + тегі + мамандығы + тобы (кіші әріппен)
            query = query.Where(s => s.SearchIndex.Contains(term));
        }
        if (f.GroupId is not null) query = query.Where(s => s.GroupId == f.GroupId);
        if (f.SpecialtyId is not null) query = query.Where(s => s.Group!.SpecialtyId == f.SpecialtyId);
        if (f.FacultyId is not null) query = query.Where(s => s.Group!.Specialty!.FacultyId == f.FacultyId);
        if (f.Course is not null) query = query.Where(s => s.Group!.Course == f.Course);
        return query;
    }

    // Skip алдында әрқашан тұрақты рет (соңында Id)
    private static IQueryable<Student> ApplySort(IQueryable<Student> q, string? sort) => sort switch
    {
        "name_desc" => q.OrderByDescending(s => s.LastName).ThenByDescending(s => s.FirstName).ThenBy(s => s.Id),
        "group" => q.OrderBy(s => s.Group!.Name).ThenBy(s => s.LastName).ThenBy(s => s.Id),
        "course" => q.OrderBy(s => s.Group!.Course).ThenBy(s => s.LastName).ThenBy(s => s.Id),
        "course_desc" => q.OrderByDescending(s => s.Group!.Course).ThenBy(s => s.LastName).ThenBy(s => s.Id),
        _ => q.OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ThenBy(s => s.Id)
    };

    public async Task<IActionResult> Details(int id)
    {
        var student = await _db.Students.AsNoTracking()
            .Include(s => s.Group).ThenInclude(g => g!.Specialty).ThenInclude(sp => sp!.Faculty)
            .FirstOrDefaultAsync(s => s.Id == id);
        if (student is null) return NotFound();
        if (student.IsArchived && !User.IsInRole(IdentitySeeder.AdminRole)) return NotFound();

        // Бағалар — құпия ақпарат: тек Admin, Teacher немесе студенттің өзі көреді
        var me = await _current.StudentAsync(User);
        var canSeeGrades = User.IsInRole(IdentitySeeder.AdminRole) || User.IsInRole(IdentitySeeder.TeacherRole) || me?.Id == student.Id;
        if (canSeeGrades)
        {
            var grades = await _db.Grades.AsNoTracking()
                .Where(g => g.StudentId == id)
                .Include(g => g.TeachingAssignment).ThenInclude(a => a!.Subject)
                .ToListAsync();
            var results = grades.Select(g => (Grade: g, Result: GradeCalculator.Calculate(g.Rk1, g.Rk2, g.Exam))).ToList();
            ViewBag.Grades = results;
            ViewBag.Gpa = GradeCalculator.Gpa(results.Select(r => (r.Result, r.Grade.TeachingAssignment!.Subject!.Credits)));

            var att = await _db.Attendance.AsNoTracking().Where(a => a.StudentId == id).ToListAsync();
            ViewBag.AttendancePercent = att.Count == 0 ? (double?)null
                : Math.Round(100.0 * att.Count(a => a.Status is AttendanceStatus.Present or AttendanceStatus.Late or AttendanceStatus.Excused) / att.Count, 1);
        }
        ViewBag.CanSeeGrades = canSeeGrades;
        return View(student);
    }

    // ---------- CREATE (Admin) ----------
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Create(int? groupId)
        => View(new StudentFormViewModel { GroupId = groupId ?? 0, Groups = await _lookups.GroupsAsync(groupId) });

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    [RequestSizeLimit(FormLimit), RequestFormLimits(MultipartBodyLengthLimit = FormLimit)]
    public async Task<IActionResult> Create(StudentFormViewModel model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            model.Groups = await _lookups.GroupsAsync(model.GroupId);
            return View(model); // қате файл болса жазба сақталмайды
        }

        var student = new Student();
        model.ApplyTo(student);
        if (model.Avatar is { Length: > 0 })
            student.ProfileImagePath = await _avatars.SaveAsync(model.Avatar);

        _db.Students.Add(student);
        await SaveOrDiscardImageAsync(student.ProfileImagePath);
        _logger.LogInformation("Студент қосылды: {Id} {Name}", student.Id, student.FullName);

        TempData["Message"] = T["«{0}» қосылды.", student.FullName].Value;
        return RedirectToAction(nameof(Details), new { id = student.Id });
    }

    // ---------- EDIT (Admin) ----------
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Edit(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();
        var model = StudentFormViewModel.From(student);
        model.Groups = await _lookups.GroupsAsync(student.GroupId);
        return View(model);
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    [RequestSizeLimit(FormLimit), RequestFormLimits(MultipartBodyLengthLimit = FormLimit)]
    public async Task<IActionResult> Edit(int id, StudentFormViewModel model)
    {
        if (id != model.Id) return BadRequest();

        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            model.ExistingImagePath = student.ProfileImagePath;
            model.Groups = await _lookups.GroupsAsync(model.GroupId);
            return View(model);
        }

        model.ApplyTo(student);
        string? oldImage = null, newImage = null;
        if (model.Avatar is { Length: > 0 })
        {
            oldImage = student.ProfileImagePath;
            newImage = await _avatars.SaveAsync(model.Avatar);
            student.ProfileImagePath = newImage;
        }

        await SaveOrDiscardImageAsync(newImage);
        _avatars.Delete(oldImage); // ескі сурет тек сәтті сақтаудан кейін өшіріледі

        TempData["Message"] = T["«{0}» өзгертілді.", student.FullName].Value;
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- МҰРАҒАТ (soft delete, Admin) ----------
    // Ескі /Students/Delete/5 сілтемелері мұрағатқа жіберу бетіне апарады
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public IActionResult Delete(int id) => RedirectToAction(nameof(Archive), new { id });

    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Archive(int id)
    {
        var student = await _db.Students.Include(s => s.Group).FirstOrDefaultAsync(s => s.Id == id);
        if (student is null) return NotFound();
        if (student.IsArchived) return RedirectToAction(nameof(Details), new { id });
        return View(new ArchiveViewModel { Id = id, FullName = student.FullName, GroupName = student.Group?.Name });
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(ArchiveViewModel model)
    {
        var student = await _db.Students.FindAsync(model.Id);
        if (student is null) return NotFound();
        if (!ArchiveViewModel.Reasons.Contains(model.Reason))
            ModelState.AddModelError(nameof(model.Reason), T["Себебін тізімнен таңдаңыз"].Value);
        if (!ModelState.IsValid)
        {
            model.FullName = student.FullName;
            return View(model);
        }

        student.IsArchived = true;
        student.ArchivedAtUtc = DateTime.UtcNow;
        student.ArchiveReason = model.Reason;
        await _db.SaveChangesAsync();
        _logger.LogInformation("Студент мұрағатқа жіберілді: {Id} ({Reason})", student.Id, model.Reason);

        TempData["Message"] = T["«{0}» мұрағатқа жіберілді ({1}).", student.FullName, model.Reason].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();
        student.IsArchived = false;
        student.ArchivedAtUtc = null;
        student.ArchiveReason = null;
        await _db.SaveChangesAsync();
        TempData["Message"] = T["«{0}» мұрағаттан қайтарылды.", student.FullName].Value;
        return RedirectToAction(nameof(Details), new { id });
    }

    // Толық жою — тек мұрағаттағы жазба үшін (бағалары мен қатысуы бірге өшеді)
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> DeletePermanently(int id)
    {
        var student = await _db.Students.Include(s => s.Group).FirstOrDefaultAsync(s => s.Id == id);
        if (student is null) return NotFound();
        if (!student.IsArchived) return RedirectToAction(nameof(Archive), new { id });
        return View("Delete", student);
    }

    [HttpPost, ActionName("DeletePermanently")]
    [Authorize(Roles = IdentitySeeder.AdminRole)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePermanentlyConfirmed(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();
        if (!student.IsArchived) return BadRequest();

        _db.Students.Remove(student);
        await _db.SaveChangesAsync();
        _avatars.Delete(student.ProfileImagePath);

        TempData["Message"] = T["«{0}» біржола жойылды.", student.FullName].Value;
        return RedirectToAction(nameof(Index), new { archived = true });
    }

    // ---------- АККАУНТҚА ШАҚЫРУ (Admin) ----------
    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Invite(int id, [FromServices] AccountInviter inviter)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();
        if (string.IsNullOrWhiteSpace(student.Email))
        {
            TempData["Error"] = T["Алдымен студенттің email-ін енгізіңіз."].Value;
            return RedirectToAction(nameof(Details), new { id });
        }
        var (user, error) = await inviter.InviteAsync(student.Email, student.FirstName, student.LastName,
            IdentitySeeder.StudentRole, Url, Request.Scheme);
        if (user is null)
        {
            TempData["Error"] = T["Шақыру жіберілмеді: {0}", error ?? ""].Value;
            return RedirectToAction(nameof(Details), new { id });
        }
        if (student.UserId is null && !await _db.Students.AnyAsync(s => s.UserId == user.Id))
        {
            student.UserId = user.Id; // Admin енгізген email — сенімді
            await _db.SaveChangesAsync();
        }
        TempData["Message"] = T["{0} адресіне шақыру жіберілді.", student.Email].Value;
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- IMPORT / EXPORT (Admin) ----------
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public IActionResult Import() => View(new ImportViewModel());

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    [RequestSizeLimit(ImportLimit), RequestFormLimits(MultipartBodyLengthLimit = ImportLimit)]
    public async Task<IActionResult> Import(ImportViewModel model, [FromServices] StudentImportService importer)
    {
        if (model.File is not { Length: > 0 })
        {
            ModelState.AddModelError(nameof(model.File), T["Файлды таңдаңыз"].Value);
            return View(model);
        }
        var ext = Path.GetExtension(model.File.FileName).ToLowerInvariant();
        if (ext is not (".xlsx" or ".csv"))
        {
            ModelState.AddModelError(nameof(model.File), T["Тек .xlsx немесе .csv файлдары"].Value);
            return View(model);
        }

        await using var stream = model.File.OpenReadStream();
        model.Result = await importer.ImportAsync(stream, model.File.FileName, model.SkipInvalid, HttpContext.RequestAborted);
        if (model.Result.Imported > 0)
            TempData["Message"] = T["{0} студент қосылды.", model.Result.Imported].Value;
        return View(model);
    }

    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public IActionResult ImportTemplate()
        => File(ExcelService.ImportTemplate(s => T[s].Value), ExcelService.ContentType, "students-template.xlsx");

    // Ағымдағы сүзгі бойынша тізімді Excel-ге шығару (Admin, Teacher)
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole + "," + IdentitySeeder.TeacherRole)]
    public async Task<IActionResult> Export([FromQuery] StudentListFilter filter)
    {
        if (!User.IsInRole(IdentitySeeder.AdminRole)) filter.Archived = false;
        filter.SearchString = string.IsNullOrWhiteSpace(filter.SearchString) ? null : filter.SearchString.Trim();
        var students = await ApplySort(ApplyFilter(_db.Students.AsNoTracking(), filter), filter.Sort)
            .Include(s => s.Group).ThenInclude(g => g!.Specialty).ThenInclude(sp => sp!.Faculty)
            .ToListAsync();
        return File(ExcelService.StudentsWorkbook(students, s => T[s].Value), ExcelService.ContentType, $"students-{DateTime.Now:yyyyMMdd}.xlsx");
    }

    // Дерекқорға сақтау сәтсіз болса, жаңа ғана жазылған сурет файлы дискіде "жетім" болып қалмауы үшін өшіріледі
    private async Task SaveOrDiscardImageAsync(string? newImagePath)
    {
        try
        {
            await _db.SaveChangesAsync();
        }
        catch
        {
            _avatars.Delete(newImagePath);
            throw;
        }
    }

    private async Task ValidateAsync(StudentFormViewModel model)
    {
        if (model.GroupId > 0 && !await _db.Groups.AnyAsync(g => g.Id == model.GroupId))
            ModelState.AddModelError(nameof(model.GroupId), T["Мұндай топ жоқ"].Value);

        if (!string.IsNullOrWhiteSpace(model.Email))
        {
            var email = model.Email.Trim().ToUpper();
            if (await _db.Students.AnyAsync(s => s.Id != model.Id && s.Email != null && s.Email.ToUpper() == email))
                ModelState.AddModelError(nameof(model.Email), T["Бұл email басқа студентке тіркелген"].Value);
        }

        if (model.Avatar is null) return;
        var error = await _avatars.ValidateAsync(model.Avatar);
        if (error is not null)
            ModelState.AddModelError(nameof(model.Avatar), error);
    }
}
