using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;

namespace StudentApp.Services;

public class ScheduleService
{
    private readonly AppDbContext _db;
    private readonly Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? _t;

    public ScheduleService(AppDbContext db, Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? t = null)
    {
        _db = db;
        _t = t;
    }

    // Аударма: localizer болмаса (unit-тест), қазақша мәтін форматталып қайтарылады
    private string Tr(string key, params object[] args)
        => _t is null ? string.Format(key, args) : _t[key, args].Value;


    /// <summary>Екі уақыт аралығы қиылыса ма? Шекаралас (бірі аяқталған сәтте екіншісі басталса) — қиылыспайды.</summary>
    public static bool Overlaps(TimeOnly start1, TimeOnly end1, TimeOnly start2, TimeOnly end2)
        => start1 < end2 && start2 < end1;

    /// <summary>
    /// Жаңа/өзгертілген сабақ үшін қақтығыстарды табады: сол күні, сол уақытта
    /// бір аудитория, бір оқытушы немесе бір топ екі сабақта болмауы керек (сол оқу жылы мен семестрде).
    /// </summary>
    public async Task<List<string>> FindConflictsAsync(ScheduleEntry entry, CancellationToken ct = default)
    {
        var a = await _db.TeachingAssignments.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == entry.TeachingAssignmentId, ct);
        if (a is null) return new() { Tr("Пән/топ табылмады.") };

        var sameDay = await _db.ScheduleEntries.AsNoTracking()
            .Include(s => s.TeachingAssignment).ThenInclude(t => t!.Subject)
            .Include(s => s.TeachingAssignment).ThenInclude(t => t!.Group)
            .Include(s => s.TeachingAssignment).ThenInclude(t => t!.Teacher)
            .Where(s => s.Id != entry.Id && s.DayOfWeek == entry.DayOfWeek
                        && s.TeachingAssignment!.AcademicYear == a.AcademicYear
                        && s.TeachingAssignment.Semester == a.Semester)
            .ToListAsync(ct);

        var conflicts = new List<string>();
        foreach (var other in sameDay.Where(o => Overlaps(entry.StartTime, entry.EndTime, o.StartTime, o.EndTime)))
        {
            var t = other.TeachingAssignment!;
            var when = $"{other.StartTime:HH\\:mm}–{other.EndTime:HH\\:mm}";
            if (string.Equals(other.Room.Trim(), entry.Room.Trim(), StringComparison.OrdinalIgnoreCase))
                conflicts.Add(Tr("{0} аудиториясы бос емес: {1} — {2} ({3}).", entry.Room, when, t.Subject?.Name ?? "", t.Group?.Name ?? ""));
            if (t.TeacherId == a.TeacherId)
                conflicts.Add(Tr("Оқытушы {0} бос емес: {1} — {2} ({3}).", t.Teacher?.FullName ?? "", when, t.Subject?.Name ?? "", t.Group?.Name ?? ""));
            if (t.GroupId == a.GroupId)
                conflicts.Add(Tr("{0} тобының сабағы бар: {1} — {2}.", t.Group?.Name ?? "", when, t.Subject?.Name ?? ""));
        }
        return conflicts;
    }

    public IQueryable<ScheduleEntry> Query() => _db.ScheduleEntries.AsNoTracking()
        .Include(s => s.TeachingAssignment).ThenInclude(t => t!.Subject)
        .Include(s => s.TeachingAssignment).ThenInclude(t => t!.Group)
        .Include(s => s.TeachingAssignment).ThenInclude(t => t!.Teacher);

    public Task<List<ScheduleEntry>> ForGroupAsync(int groupId, string year, int semester) => Query()
        .Where(s => s.TeachingAssignment!.GroupId == groupId && s.TeachingAssignment.AcademicYear == year && s.TeachingAssignment.Semester == semester)
        .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ToListAsync();

    public Task<List<ScheduleEntry>> ForTeacherAsync(int teacherId, string year, int semester) => Query()
        .Where(s => s.TeachingAssignment!.TeacherId == teacherId && s.TeachingAssignment.AcademicYear == year && s.TeachingAssignment.Semester == semester)
        .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ToListAsync();

    public Task<List<ScheduleEntry>> ForRoomAsync(string room, string year, int semester) => Query()
        .Where(s => s.Room == room && s.TeachingAssignment!.AcademicYear == year && s.TeachingAssignment.Semester == semester)
        .OrderBy(s => s.DayOfWeek).ThenBy(s => s.StartTime).ToListAsync();
}
