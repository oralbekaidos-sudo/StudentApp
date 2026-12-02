using StudentApp.Models;
using StudentApp.Services;

namespace StudentApp.ViewModels;

public class GradeRowInput
{
    public int StudentId { get; set; }
    public string? StudentName { get; set; }
    public int? Rk1 { get; set; }
    public int? Rk2 { get; set; }
    public int? Exam { get; set; }
    public GradeResult? Result { get; set; }
}

public class GradebookViewModel
{
    public TeachingAssignment Assignment { get; set; } = null!;
    public List<GradeRowInput> Rows { get; set; } = new();
}

public class AttendanceRowInput
{
    public int StudentId { get; set; }
    public string? StudentName { get; set; }
    public AttendanceStatus Status { get; set; }
}

public class AttendanceTakeViewModel
{
    public TeachingAssignment Assignment { get; set; } = null!;
    public DateOnly Date { get; set; }
    public List<AttendanceRowInput> Rows { get; set; } = new();
    public List<DateOnly> RecentDates { get; set; } = new();
}

public class AttendanceReportRow
{
    public string StudentName { get; set; } = string.Empty;
    public int StudentId { get; set; }
    public int Total { get; set; }
    public int Present { get; set; }
    public int Late { get; set; }
    public int Absent { get; set; }
    public int Excused { get; set; }
    public Dictionary<DateOnly, AttendanceStatus> ByDate { get; set; } = new();

    /// <summary>Себепсіз жіберілген сабақ пайызы. Қазақстанда әдетте 20–25%-дан асса, емтиханға жіберілмеу қаупі бар.</summary>
    public double AbsentPercent => Total == 0 ? 0 : Math.Round(100.0 * Absent / Total, 1);
}

public class AttendanceReportViewModel
{
    public TeachingAssignment Assignment { get; set; } = null!;
    public List<DateOnly> Dates { get; set; } = new();
    public List<AttendanceReportRow> Rows { get; set; } = new();
    public const double WarningPercent = 20;
}

public class WeekScheduleViewModel
{
    public string Title { get; set; } = string.Empty;
    public string AcademicYear { get; set; } = string.Empty;
    public int Semester { get; set; }
    public List<ScheduleEntry> Entries { get; set; } = new();
    public string Mode { get; set; } = "group"; // group | teacher | room — қай мәлімет көрсетілетіні
}
