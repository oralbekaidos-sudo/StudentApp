using System.ComponentModel.DataAnnotations;

namespace StudentApp.ViewModels;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Email міндетті")]
    [EmailAddress(ErrorMessage = "Email форматы қате")]
    [Display(Name = "Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Аты міндетті")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Аты 2–50 таңба болуы керек")]
    [Display(Name = "Аты")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Тегі міндетті")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Тегі 2–50 таңба болуы керек")]
    [Display(Name = "Тегі")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Құпиясөз міндетті")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Құпиясөз кемінде 8 таңба")]
    [DataType(DataType.Password)]
    [Display(Name = "Құпиясөз")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Құпиясөзді қайталаңыз")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Құпиясөздер сәйкес емес")]
    [Display(Name = "Құпиясөзді растау")]
    public string ConfirmPassword { get; set; } = string.Empty;

    // Ескерту: мұнда Role өрісі ЖОҚ — рөлді формадан қабылдауға болмайды (over-posting)
}
