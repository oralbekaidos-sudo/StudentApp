using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

public enum LessonType
{
    [Display(Name = "Дәріс")] Lecture = 0,
    [Display(Name = "Практика")] Practice = 1,
    [Display(Name = "Зертхана")] Lab = 2
}

public class ScheduleEntry
{
    public int Id { get; set; }

    [Display(Name = "Пән / топ")]
    public int TeachingAssignmentId { get; set; }
    public TeachingAssignment? TeachingAssignment { get; set; }

    // 1 = дүйсенбі ... 6 = сенбі
    [Range(1, 6, ErrorMessage = "Күн 1–6 (дүйсенбі–сенбі)")]
    [Display(Name = "Күн")]
    public int DayOfWeek { get; set; } = 1;

    [Display(Name = "Басталуы")]
    public TimeOnly StartTime { get; set; } = new(8, 30);

    [Display(Name = "Аяқталуы")]
    public TimeOnly EndTime { get; set; } = new(9, 20);

    [Required(ErrorMessage = "Аудитория міндетті"), StringLength(20)]
    [Display(Name = "Аудитория")]
    public string Room { get; set; } = string.Empty;

    [Display(Name = "Сабақ түрі")]
    public LessonType LessonType { get; set; }
}
