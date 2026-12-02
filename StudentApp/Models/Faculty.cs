using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

public class Faculty
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Атауы міндетті"), StringLength(150)]
    [Display(Name = "Факультет")]
    public string Name { get; set; } = string.Empty;

    [StringLength(20)]
    [Display(Name = "Қысқаша атауы")]
    public string? ShortName { get; set; }

    public List<Specialty> Specialties { get; set; } = new();
    public List<Teacher> Teachers { get; set; } = new();
}
