using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StudentApp.Models;

public class Student
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Аты")]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(50)]
    [Display(Name = "Тегі")]
    public string LastName { get; set; } = string.Empty;

    // Аккаунтпен байланыстыру үшін (тіркелуде email расталғаннан кейін ғана байланысады)
    [StringLength(256), EmailAddress]
    [Display(Name = "Email")]
    public string? Email { get; set; }

    [Display(Name = "Топ")]
    public int GroupId { get; set; }
    public StudyGroup? Group { get; set; }

    // Жүйедегі аккаунт (болмауы мүмкін)
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    // 6-апта: аватардың салыстырмалы жолы (мысалы, /uploads/avatars/<guid>.png). Сурет болмаса null.
    [StringLength(260)]
    public string? ProfileImagePath { get; set; }

    // Іздеуге арналған кіші әріпті индекс (аты + тегі + мамандығы + тобы).
    // SQLite-та LIKE/instr кириллицада регистрге сезімтал, сондықтан қалыпқа келтірілген көшірме сақталады.
    [StringLength(400)]
    public string SearchIndex { get; set; } = string.Empty;

    // Мұрағат (soft delete): бітірген/шығарылған студент жойылмайды
    public bool IsArchived { get; set; }
    public DateTime? ArchivedAtUtc { get; set; }
    [StringLength(100)]
    public string? ArchiveReason { get; set; }

    public List<Grade> Grades { get; set; } = new();
    public List<AttendanceRecord> Attendance { get; set; } = new();

    [NotMapped]
    public string FullName => $"{LastName} {FirstName}";

    public static string BuildSearchIndex(string first, string last, string? specialty, string? group)
        => $"{first} {last} {specialty} {group}".Trim().ToLowerInvariant();
}
