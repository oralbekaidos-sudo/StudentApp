using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StudentApp.Models;

// "Пән + топ + оқытушы + семестр" — журнал, қатысу және сабақ кестесі осыған байланады
public class TeachingAssignment
{
    public int Id { get; set; }

    [Display(Name = "Пән")]
    public int SubjectId { get; set; }
    public Subject? Subject { get; set; }

    [Display(Name = "Топ")]
    public int GroupId { get; set; }
    public StudyGroup? Group { get; set; }

    [Display(Name = "Оқытушы")]
    public int TeacherId { get; set; }
    public Teacher? Teacher { get; set; }

    [Required(ErrorMessage = "Оқу жылы міндетті"), StringLength(9)]
    [RegularExpression(@"^\d{4}-\d{4}$", ErrorMessage = "Форматы: 2026-2027")]
    [Display(Name = "Оқу жылы")]
    public string AcademicYear { get; set; } = string.Empty;

    [Range(1, 2, ErrorMessage = "Семестр 1 немесе 2")]
    [Display(Name = "Семестр")]
    public int Semester { get; set; } = 1;

    public List<Grade> Grades { get; set; } = new();
    public List<AttendanceRecord> Attendance { get; set; } = new();
    public List<ScheduleEntry> ScheduleEntries { get; set; } = new();

    [NotMapped]
    public string Title => $"{Subject?.Name} · {Group?.Name} · {AcademicYear}/{Semester}";
}
