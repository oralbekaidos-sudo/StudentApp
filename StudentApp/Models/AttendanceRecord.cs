using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

public enum AttendanceStatus
{
    [Display(Name = "Келді")] Present = 0,
    [Display(Name = "Келмеді")] Absent = 1,
    [Display(Name = "Кешікті")] Late = 2,
    [Display(Name = "Себепті")] Excused = 3
}

public class AttendanceRecord
{
    public int Id { get; set; }

    public int TeachingAssignmentId { get; set; }
    public TeachingAssignment? TeachingAssignment { get; set; }

    public int StudentId { get; set; }
    public Student? Student { get; set; }

    public DateOnly Date { get; set; }
    public AttendanceStatus Status { get; set; }
}
