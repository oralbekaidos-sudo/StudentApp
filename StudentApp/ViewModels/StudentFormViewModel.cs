using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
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

    [EmailAddress(ErrorMessage = "Email форматы қате"), StringLength(256)]
    [Display(Name = "Email (аккаунтпен байланыстыру үшін)")]
    public string? Email { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Топты таңдаңыз")]
    [Display(Name = "Топ")]
    public int GroupId { get; set; }

    [Display(Name = "Аватар (JPG/PNG, ≤ 2 МБ)")]
    public IFormFile? Avatar { get; set; }

    // Тек көрсету үшін (Edit бетінде қазіргі сурет)
    public string? ExistingImagePath { get; set; }

    [ValidateNever]
    public SelectList? Groups { get; set; }

    public static StudentFormViewModel From(Student s) => new()
    {
        Id = s.Id, FirstName = s.FirstName, LastName = s.LastName, Email = s.Email,
        GroupId = s.GroupId, ExistingImagePath = s.ProfileImagePath
    };

    public void ApplyTo(Student s)
    {
        s.FirstName = FirstName.Trim();
        s.LastName = LastName.Trim();
        s.Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim();
        s.GroupId = GroupId;
    }
}
