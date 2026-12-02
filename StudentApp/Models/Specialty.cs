using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

public class Specialty
{
    public int Id { get; set; }

    [StringLength(20)]
    [Display(Name = "Коды")]
    public string? Code { get; set; }

    [Required(ErrorMessage = "Атауы міндетті"), StringLength(100)]
    [Display(Name = "Мамандық")]
    public string Name { get; set; } = string.Empty;

    [Display(Name = "Факультет")]
    public int FacultyId { get; set; }
    public Faculty? Faculty { get; set; }

    public List<StudyGroup> Groups { get; set; } = new();
}
