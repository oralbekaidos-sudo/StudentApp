using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

public enum AnnouncementAudience
{
    [Display(Name = "Барлығы")] All = 0,
    [Display(Name = "Факультет")] Faculty = 1,
    [Display(Name = "Курс")] Course = 2,
    [Display(Name = "Топ")] Group = 3,
    [Display(Name = "Оқытушылар")] Teachers = 4
}

public class Announcement
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Тақырып міндетті"), StringLength(200)]
    [Display(Name = "Тақырып")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Мәтін міндетті"), StringLength(4000)]
    [Display(Name = "Мәтін")]
    public string Body { get; set; } = string.Empty;

    [Display(Name = "Кімге")]
    public AnnouncementAudience Audience { get; set; }

    [Display(Name = "Факультет")]
    public int? FacultyId { get; set; }
    public Faculty? Faculty { get; set; }

    [Display(Name = "Курс")]
    public int? Course { get; set; }

    [Display(Name = "Топ")]
    public int? GroupId { get; set; }
    public StudyGroup? Group { get; set; }

    public string? AuthorId { get; set; }
    public ApplicationUser? Author { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
