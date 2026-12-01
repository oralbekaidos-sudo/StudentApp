using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;
using StudentApp.ViewModels;

namespace StudentApp.Controllers;

[Authorize] // бүкіл контроллер: тек жүйеге кірген пайдаланушылар
public class StudentsController : Controller
{
    public const int PageSize = 5;
    private const long FormLimit = 5 * 1024 * 1024; // сұраныс шегі; 2 МБ ережесін AvatarStorage тексереді

    private readonly AppDbContext _db;
    private readonly IAvatarStorage _avatars;
    private readonly ILogger<StudentsController> _logger;

    public StudentsController(AppDbContext db, IAvatarStorage avatars, ILogger<StudentsController> logger)
    {
        _db = db;
        _avatars = avatars;
        _logger = logger;
    }

    // GET /Students?searchString=...&pageNumber=2  — Admin де, Student де көреді
    public async Task<IActionResult> Index(string? searchString, int pageNumber = 1)
    {
        IQueryable<Student> query = _db.Students.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(searchString))
        {
            searchString = searchString.Trim();
            var term = searchString.ToLowerInvariant();
            // SearchIndex = аты + тегі + мамандығы (кіші әріппен)
            query = query.Where(s => s.SearchIndex.Contains(term));
        }

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
        pageNumber = Math.Clamp(pageNumber, 1, totalPages); // 1-ден кем емес, соңғы беттен артық емес

        var items = await query
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ThenBy(s => s.Id) // Skip алдында тұрақты рет
            .Skip((pageNumber - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new StudentListViewModel
        {
            Items = items,
            SearchString = searchString,
            PageNumber = pageNumber,
            PageSize = PageSize,
            TotalCount = totalCount
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var student = await _db.Students.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
        return student is null ? NotFound() : View(student);
    }

    // ---------- CREATE (Admin) ----------
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public IActionResult Create() => View(new StudentFormViewModel());

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    [RequestSizeLimit(FormLimit), RequestFormLimits(MultipartBodyLengthLimit = FormLimit)]
    public async Task<IActionResult> Create(StudentFormViewModel model)
    {
        await ValidateAvatarAsync(model);
        if (!ModelState.IsValid)
            return View(model); // қате файл болса жазба сақталмайды

        var student = new Student();
        model.ApplyTo(student);
        if (model.Avatar is { Length: > 0 })
            student.ProfileImagePath = await _avatars.SaveAsync(model.Avatar);

        _db.Students.Add(student);
        await SaveOrDiscardImageAsync(student.ProfileImagePath);
        _logger.LogInformation("Студент қосылды: {Id} {Name}", student.Id, student.FullName);

        TempData["Message"] = $"«{student.FullName}» қосылды.";
        return RedirectToAction(nameof(Details), new { id = student.Id });
    }

    // ---------- EDIT (Admin) ----------
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Edit(int id)
    {
        var student = await _db.Students.FindAsync(id);
        return student is null ? NotFound() : View(StudentFormViewModel.From(student));
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    [RequestSizeLimit(FormLimit), RequestFormLimits(MultipartBodyLengthLimit = FormLimit)]
    public async Task<IActionResult> Edit(int id, StudentFormViewModel model)
    {
        if (id != model.Id) return BadRequest();

        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        await ValidateAvatarAsync(model);
        if (!ModelState.IsValid)
        {
            model.ExistingImagePath = student.ProfileImagePath;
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

        TempData["Message"] = $"«{student.FullName}» өзгертілді.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- DELETE (Admin) ----------
    [HttpGet, Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Delete(int id)
    {
        var student = await _db.Students.FindAsync(id);
        return student is null ? NotFound() : View(student);
    }

    [HttpPost, ActionName("Delete")]
    [Authorize(Roles = IdentitySeeder.AdminRole)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var student = await _db.Students.FindAsync(id);
        if (student is null) return NotFound();

        _db.Students.Remove(student);
        await _db.SaveChangesAsync();
        _avatars.Delete(student.ProfileImagePath);

        TempData["Message"] = $"«{student.FullName}» жойылды.";
        return RedirectToAction(nameof(Index));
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

    private async Task ValidateAvatarAsync(StudentFormViewModel model)
    {
        if (model.Avatar is null) return;
        var error = await _avatars.ValidateAsync(model.Avatar);
        if (error is not null)
            ModelState.AddModelError(nameof(model.Avatar), error);
    }
}
