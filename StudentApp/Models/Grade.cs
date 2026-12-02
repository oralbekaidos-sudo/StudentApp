using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

// Қазақстандағы кредиттік жүйе: РК1, РК2 (рейтинг) және емтихан, әрқайсысы 0–100
public class Grade
{
    public int Id { get; set; }

    public int TeachingAssignmentId { get; set; }
    public TeachingAssignment? TeachingAssignment { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    [Range(0, 100)] public int? Rk1 { get; set; }
    [Range(0, 100)] public int? Rk2 { get; set; }
    [Range(0, 100)] public int? Exam { get; set; }

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
