using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;
using StudentApp.ViewModels;

namespace StudentApp.Controllers;

/// <summary>Электрондық журнал: РК1, РК2, емтихан. Оқытушы тек өз пәндерін, Admin — барлығын.</summary>
[Authorize(Roles = IdentitySeeder.AdminRole + "," + IdentitySeeder.TeacherRole)]
public class GradebookController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly CurrentPerson _current;
    private readonly ILogger<GradebookController> _logger;

    public GradebookController(AppDbContext db, CurrentPerson current, ILogger<GradebookController> logger)
    {
        _db = db;
        _current = current;
        _logger = logger;
    }

    // Оқытушының (немесе Admin үшін барлық) пәндері
    public async Task<IActionResult> Index(string? year)
    {
        year ??= Lookups.CurrentAcademicYear();
        var q = _db.TeachingAssignments.AsNoTracking()
            .Include(a => a.Subject).Include(a => a.Group).Include(a => a.Teacher)
            .Where(a => a.AcademicYear == year);
        if (!User.IsInRole(IdentitySeeder.AdminRole))
        {
            var teacher = await _current.TeacherAsync(User);
            if (teacher is null) return View("NoTeacher");
            q = q.Where(a => a.TeacherId == teacher.Id);
        }
        ViewBag.Year = year;
        ViewBag.Years = await _db.TeachingAssignments.Select(a => a.AcademicYear).Distinct().OrderByDescending(y => y).ToListAsync();
        return View(await q.OrderBy(a => a.Semester).ThenBy(a => a.Group!.Name).ThenBy(a => a.Subject!.Name).ToListAsync());
    }

    public async Task<IActionResult> Edit(int id)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var model = await BuildAsync(id);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, List<GradeRowInput> rows)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var assignment = await _db.TeachingAssignments.FindAsync(id);
        if (assignment is null) return NotFound();

        // Тек осы топтың студенттеріне баға қоюға болады (жалған StudentId жіберуден қорғаныс)
        var allowed = await _db.Students.Where(s => s.GroupId == assignment.GroupId && !s.IsArchived)
            .Select(s => s.Id).ToListAsync();
        var existing = await _db.Grades.Where(g => g.TeachingAssignmentId == id).ToDictionaryAsync(g => g.StudentId);

        var errors = 0;
        foreach (var row in rows)
        {
            if (!allowed.Contains(row.StudentId)) continue;
            if (new[] { row.Rk1, row.Rk2, row.Exam }.Any(v => v is < 0 or > 100)) { errors++; continue; }

            if (!existing.TryGetValue(row.StudentId, out var g))
            {
                if (row.Rk1 is null && row.Rk2 is null && row.Exam is null) continue; // бос жолды сақтамаймыз
                g = new Grade { TeachingAssignmentId = id, StudentId = row.StudentId };
                _db.Grades.Add(g);
            }
            if (g.Rk1 != row.Rk1 || g.Rk2 != row.Rk2 || g.Exam != row.Exam)
            {
                g.Rk1 = row.Rk1;
                g.Rk2 = row.Rk2;
                g.Exam = row.Exam;
                g.UpdatedAtUtc = DateTime.UtcNow;
            }
        }

        var saved = await _db.SaveChangesAsync();
        _logger.LogInformation("Журнал сақталды: assignment {Id}, {Count} өзгеріс, {User}", id, saved, User.Identity?.Name);
        if (errors > 0)
            TempData["Error"] = T["{0} жолда баға 0–100 аралығынан тыс — олар сақталмады.", errors].Value;
        TempData["Message"] = T["Бағалар сақталды."].Value;
        return RedirectToAction(nameof(Edit), new { id });
    }

    public async Task<IActionResult> Export(int id)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var model = await BuildAsync(id);
        if (model is null) return NotFound();
        var rows = model.Rows.Select(r => new GradeSheetRow(r.StudentName!, r.Rk1, r.Rk2, r.Exam, r.Result!));
        var name = $"vedomost-{model.Assignment.Group?.Name}-{model.Assignment.Subject?.Code ?? model.Assignment.SubjectId.ToString()}.xlsx";
        return File(ExcelService.GradeSheet(model.Assignment, rows, s => T[s].Value), ExcelService.ContentType, name);
    }

    // Нағыз PDF файл (QuestPDF) — қол қоюға және мұрағатқа арналған ведомость
    public async Task<IActionResult> Pdf(int id)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var model = await BuildAsync(id);
        if (model is null) return NotFound();
        var rows = model.Rows.Select(r => new GradeSheetRow(r.StudentName!, r.Rk1, r.Rk2, r.Exam, r.Result!)).ToList();
        var name = $"vedomost-{model.Assignment.Group?.Name}-{model.Assignment.Subject?.Code ?? model.Assignment.SubjectId.ToString()}.pdf";
        return File(PdfService.GradeSheet(model.Assignment, rows, s => T[s].Value), PdfService.ContentType, name);
    }

    // Басып шығаруға (немесе браузерде PDF ретінде сақтауға) арналған ведомость
    public async Task<IActionResult> Print(int id)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var model = await BuildAsync(id);
        return model is null ? NotFound() : View(model);
    }

    private async Task<GradebookViewModel?> BuildAsync(int id)
    {
        var a = await _db.TeachingAssignments.AsNoTracking()
            .Include(x => x.Subject).Include(x => x.Group).Include(x => x.Teacher)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (a is null) return null;

        var students = await _db.Students.AsNoTracking()
            .Where(s => s.GroupId == a.GroupId && !s.IsArchived)
            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToListAsync();
        var grades = await _db.Grades.AsNoTracking().Where(g => g.TeachingAssignmentId == id).ToDictionaryAsync(g => g.StudentId);

        return new GradebookViewModel
        {
            Assignment = a,
            Rows = students.Select(s =>
            {
                grades.TryGetValue(s.Id, out var g);
                return new GradeRowInput
                {
                    StudentId = s.Id, StudentName = s.FullName, Rk1 = g?.Rk1, Rk2 = g?.Rk2, Exam = g?.Exam,
                    Result = GradeCalculator.Calculate(g?.Rk1, g?.Rk2, g?.Exam)
                };
            }).ToList()
        };
    }
}

/// <summary>Сабаққа қатысу: оқытушы күн сайын белгілейді, есепте жіберілген сабақ пайызы көрсетіледі.</summary>
[Authorize(Roles = IdentitySeeder.AdminRole + "," + IdentitySeeder.TeacherRole)]
public class AttendanceController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly CurrentPerson _current;

    public AttendanceController(AppDbContext db, CurrentPerson current)
    {
        _db = db;
        _current = current;
    }

    public async Task<IActionResult> Take(int id, DateOnly? date)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var a = await LoadAssignmentAsync(id);
        if (a is null) return NotFound();

        var day = date ?? DateOnly.FromDateTime(DateTime.Today);
        var students = await ActiveStudentsAsync(a.GroupId);
        var marks = await _db.Attendance.AsNoTracking()
            .Where(x => x.TeachingAssignmentId == id && x.Date == day)
            .ToDictionaryAsync(x => x.StudentId, x => x.Status);

        return View(new AttendanceTakeViewModel
        {
            Assignment = a,
            Date = day,
            Rows = students.Select(s => new AttendanceRowInput
            {
                StudentId = s.Id, StudentName = s.FullName,
                Status = marks.TryGetValue(s.Id, out var st) ? st : AttendanceStatus.Present
            }).ToList(),
            RecentDates = await _db.Attendance.Where(x => x.TeachingAssignmentId == id)
                .Select(x => x.Date).Distinct().OrderByDescending(d => d).Take(10).ToListAsync()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Take(int id, DateOnly date, List<AttendanceRowInput> rows)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var a = await _db.TeachingAssignments.FindAsync(id);
        if (a is null) return NotFound();
        if (date > DateOnly.FromDateTime(DateTime.Today))
        {
            TempData["Error"] = T["Болашақ күнге қатысу белгілеуге болмайды."].Value;
            return RedirectToAction(nameof(Take), new { id });
        }

        var allowed = (await ActiveStudentsAsync(a.GroupId)).Select(s => s.Id).ToHashSet();
        var existing = await _db.Attendance.Where(x => x.TeachingAssignmentId == id && x.Date == date)
            .ToDictionaryAsync(x => x.StudentId);

        foreach (var row in rows.Where(r => allowed.Contains(r.StudentId) && Enum.IsDefined(r.Status)))
        {
            if (existing.TryGetValue(row.StudentId, out var rec))
                rec.Status = row.Status;
            else
                _db.Attendance.Add(new AttendanceRecord { TeachingAssignmentId = id, StudentId = row.StudentId, Date = date, Status = row.Status });
        }
        await _db.SaveChangesAsync();
        TempData["Message"] = T["{0:dd.MM.yyyy} күнгі қатысу сақталды.", date].Value;
        return RedirectToAction(nameof(Take), new { id, date = date.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> Report(int id)
    {
        if (!await _current.CanManageAssignmentAsync(User, id)) return Forbid();
        var a = await LoadAssignmentAsync(id);
        if (a is null) return NotFound();

        var students = await ActiveStudentsAsync(a.GroupId);
        var records = await _db.Attendance.AsNoTracking().Where(x => x.TeachingAssignmentId == id).ToListAsync();
        var dates = records.Select(r => r.Date).Distinct().OrderBy(d => d).ToList();

        var rows = students.Select(s =>
        {
            var mine = records.Where(r => r.StudentId == s.Id).ToList();
            return new AttendanceReportRow
            {
                StudentId = s.Id,
                StudentName = s.FullName,
                Total = mine.Count,
                Present = mine.Count(r => r.Status == AttendanceStatus.Present),
                Late = mine.Count(r => r.Status == AttendanceStatus.Late),
                Absent = mine.Count(r => r.Status == AttendanceStatus.Absent),
                Excused = mine.Count(r => r.Status == AttendanceStatus.Excused),
                ByDate = mine.GroupBy(r => r.Date).ToDictionary(g => g.Key, g => g.First().Status)
            };
        }).ToList();

        return View(new AttendanceReportViewModel { Assignment = a, Dates = dates, Rows = rows });
    }

    private Task<TeachingAssignment?> LoadAssignmentAsync(int id) => _db.TeachingAssignments.AsNoTracking()
        .Include(x => x.Subject).Include(x => x.Group).Include(x => x.Teacher)
        .FirstOrDefaultAsync(x => x.Id == id);

    private Task<List<Student>> ActiveStudentsAsync(int groupId) => _db.Students.AsNoTracking()
        .Where(s => s.GroupId == groupId && !s.IsArchived)
        .OrderBy(s => s.LastName).ThenBy(s => s.FirstName).ToListAsync();
}

/// <summary>Сабақ кестесі: Admin басқарады (қақтығыс тексерісімен), барлығы көре алады.</summary>
[Authorize]
public class ScheduleController : LocalizedController
{
    private readonly AppDbContext _db;
    private readonly ScheduleService _schedule;
    private readonly Lookups _lookups;
    private readonly CurrentPerson _current;

    public ScheduleController(AppDbContext db, ScheduleService schedule, Lookups lookups, CurrentPerson current)
    {
        _db = db;
        _schedule = schedule;
        _lookups = lookups;
        _current = current;
    }

    // Admin: барлық кесте жазбаларының тізімі
    [Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Index(int? groupId, string? year, int? semester)
    {
        year ??= Lookups.CurrentAcademicYear();
        semester ??= Lookups.CurrentSemester();
        var q = _schedule.Query().Where(s => s.TeachingAssignment!.AcademicYear == year && s.TeachingAssignment.Semester == semester);
        if (groupId is not null) q = q.Where(s => s.TeachingAssignment!.GroupId == groupId);
        ViewBag.Groups = await _lookups.GroupsAsync(groupId);
        ViewBag.Year = year;
        ViewBag.Semester = semester;
        return View(await q.OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ThenBy(s => s.Room).ToListAsync());
    }

    // Кірген пайдаланушының өз кестесі
    public async Task<IActionResult> My()
    {
        var teacher = await _current.TeacherAsync(User);
        if (teacher is not null) return RedirectToAction(nameof(Teacher), new { id = teacher.Id });
        var student = await _current.StudentAsync(User);
        if (student is not null) return RedirectToAction(nameof(Group), new { id = student.GroupId });
        return User.IsInRole(IdentitySeeder.AdminRole) ? RedirectToAction(nameof(Index)) : View("NoLink");
    }

    public async Task<IActionResult> Group(int id, string? year, int? semester)
    {
        var g = await _db.Groups.FindAsync(id);
        if (g is null) return NotFound();
        var (y, s) = (year ?? Lookups.CurrentAcademicYear(), semester ?? Lookups.CurrentSemester());
        return View("Week", new WeekScheduleViewModel
        {
            Title = T["{0} тобының кестесі", g.Name].Value, AcademicYear = y, Semester = s, Mode = "group",
            Entries = await _schedule.ForGroupAsync(id, y, s)
        });
    }

    public async Task<IActionResult> Teacher(int id, string? year, int? semester)
    {
        var t = await _db.Teachers.FindAsync(id);
        if (t is null) return NotFound();
        var (y, s) = (year ?? Lookups.CurrentAcademicYear(), semester ?? Lookups.CurrentSemester());
        return View("Week", new WeekScheduleViewModel
        {
            Title = T["{0} — сабақ кестесі", t.FullName].Value, AcademicYear = y, Semester = s, Mode = "teacher",
            Entries = await _schedule.ForTeacherAsync(id, y, s)
        });
    }

    public async Task<IActionResult> Room(string id, string? year, int? semester)
    {
        var (y, s) = (year ?? Lookups.CurrentAcademicYear(), semester ?? Lookups.CurrentSemester());
        return View("Week", new WeekScheduleViewModel
        {
            Title = T["{0} аудиториясының кестесі", id].Value, AcademicYear = y, Semester = s, Mode = "room",
            Entries = await _schedule.ForRoomAsync(id, y, s)
        });
    }

    [Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Create(int? assignmentId)
    {
        ViewBag.Assignments = await _lookups.AssignmentsAsync(assignmentId);
        return View("Form", new ScheduleEntry { TeachingAssignmentId = assignmentId ?? 0 });
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ScheduleEntry model)
    {
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Assignments = await _lookups.AssignmentsAsync(model.TeachingAssignmentId);
            return View("Form", model);
        }
        _db.ScheduleEntries.Add(Copy(model, new ScheduleEntry()));
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Сабақ кестеге қосылды."].Value;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdminRole)]
    public async Task<IActionResult> Edit(int id)
    {
        var e = await _db.ScheduleEntries.FindAsync(id);
        if (e is null) return NotFound();
        ViewBag.Assignments = await _lookups.AssignmentsAsync(e.TeachingAssignmentId);
        return View("Form", e);
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ScheduleEntry model)
    {
        var e = await _db.ScheduleEntries.FindAsync(id);
        if (e is null) return NotFound();
        model.Id = id;
        await ValidateAsync(model);
        if (!ModelState.IsValid)
        {
            ViewBag.Assignments = await _lookups.AssignmentsAsync(model.TeachingAssignmentId);
            return View("Form", model);
        }
        Copy(model, e);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Сақталды."].Value;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = IdentitySeeder.AdminRole), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var e = await _db.ScheduleEntries.FindAsync(id);
        if (e is null) return NotFound();
        _db.ScheduleEntries.Remove(e);
        await _db.SaveChangesAsync();
        TempData["Message"] = T["Сабақ кестеден алынды."].Value;
        return RedirectToAction(nameof(Index));
    }

    private static ScheduleEntry Copy(ScheduleEntry src, ScheduleEntry dst)
    {
        dst.TeachingAssignmentId = src.TeachingAssignmentId;
        dst.DayOfWeek = src.DayOfWeek;
        dst.StartTime = src.StartTime;
        dst.EndTime = src.EndTime;
        dst.Room = src.Room.Trim();
        dst.LessonType = src.LessonType;
        return dst;
    }

    private async Task ValidateAsync(ScheduleEntry m)
    {
        if (m.EndTime <= m.StartTime)
            ModelState.AddModelError(nameof(m.EndTime), T["Аяқталу уақыты басталудан кейін болуы керек"].Value);
        if (!ModelState.IsValid) return;
        foreach (var c in await _schedule.FindConflictsAsync(m))
            ModelState.AddModelError(string.Empty, c);
    }
}
