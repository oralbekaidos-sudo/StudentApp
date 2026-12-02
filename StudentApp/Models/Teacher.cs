using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace StudentApp.Models;

public class Teacher
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Аты міндетті"), StringLength(50)]
    [Display(Name = "Аты")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Тегі міндетті"), StringLength(50)]
    [Display(Name = "Тегі")]
    public string LastName { get; set; } = string.Empty;

    [StringLength(100)]
    [Display(Name = "Лауазымы")]
    public string? Position { get; set; }

    [Required(ErrorMessage = "Email міндетті"), StringLength(256), EmailAddress(ErrorMessage = "Email форматы қате")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Факультет")]
    public int? FacultyId { get; set; }
    public Faculty? Faculty { get; set; }

    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    public List<TeachingAssignment> Assignments { get; set; } = new();

    [NotMapped]
    public string FullName => $"{LastName} {FirstName}";
}
