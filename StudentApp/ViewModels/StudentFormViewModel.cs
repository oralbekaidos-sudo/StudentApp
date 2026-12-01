using System.ComponentModel.DataAnnotations;
using StudentApp.Models;

namespace StudentApp.ViewModels;

// Create/Edit формасына арналған ViewModel: Domain модельден бөлек (over-posting қорғанысы)
public class StudentFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Аты міндетті"), StringLength(50, MinimumLength = 2, ErrorMessage = "Аты 2–50 таңба")]
    [Display(Name = "Аты")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Тегі міндетті"), StringLength(50, MinimumLength = 2, ErrorMessage = "Тегі 2–50 таңба")]
    [Display(Name = "Тегі")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Мамандығы міндетті"), StringLength(100)]
    [Display(Name = "Мамандығы")]
    public string Specialty { get; set; } = string.Empty;

    [Required(ErrorMessage = "Тобы міндетті"), StringLength(20)]
    [Display(Name = "Тобы")]
    public string Group { get; set; } = string.Empty;

    [Range(1, 4, ErrorMessage = "Курс 1-ден 4-ке дейін")]
    [Display(Name = "Курс")]
    public int Course { get; set; } = 1;

    [Display(Name = "Аватар (JPG/PNG, ≤ 2 МБ)")]
    public IFormFile? Avatar { get; set; }

    // Тек көрсету үшін (Edit бетінде қазіргі сурет)
    public string? ExistingImagePath { get; set; }

    public static StudentFormViewModel From(Student s) => new()
    {
        Id = s.Id, FirstName = s.FirstName, LastName = s.LastName, Specialty = s.Specialty,
        Group = s.Group, Course = s.Course, ExistingImagePath = s.ProfileImagePath
    };

    public void ApplyTo(Student s)
    {
        s.FirstName = FirstName.Trim();
        s.LastName = LastName.Trim();
        s.Specialty = Specialty.Trim();
        s.Group = Group.Trim();
        s.Course = Course;
    }
}
