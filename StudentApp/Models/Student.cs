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

    [Required, StringLength(100)]
    [Display(Name = "Мамандығы")]
    public string Specialty { get; set; } = string.Empty;

    [Required, StringLength(20)]
    [Display(Name = "Тобы")]
    public string Group { get; set; } = string.Empty;

    [Range(1, 4)]
    [Display(Name = "Курс")]
    public int Course { get; set; }

    // 6-апта: аватардың салыстырмалы жолы (мысалы, /uploads/avatars/<guid>.png). Сурет болмаса null.
    [StringLength(260)]
    public string? ProfileImagePath { get; set; }

    // Іздеуге арналған кіші әріпті индекс (аты + тегі + мамандығы).
    // SQLite-та LIKE/instr кириллицада регистрге сезімтал, сондықтан қалыпқа келтірілген көшірме сақталады.
    [StringLength(220)]
    public string SearchIndex { get; set; } = string.Empty;

    [NotMapped]
    public string FullName => $"{LastName} {FirstName}";

    public static string BuildSearchIndex(string first, string last, string specialty)
        => $"{first} {last} {specialty}".Trim().ToLowerInvariant();
}
