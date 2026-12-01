using System.ComponentModel.DataAnnotations;

namespace StudentApp.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Email міндетті")]
    [EmailAddress(ErrorMessage = "Email форматы қате")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Құпиясөз міндетті")]
    [DataType(DataType.Password)]
    [Display(Name = "Құпиясөз")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Мені есте сақта")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}
