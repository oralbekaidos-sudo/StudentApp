using System.ComponentModel.DataAnnotations;

namespace StudentApp.ViewModels;

public class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Email міндетті"), EmailAddress(ErrorMessage = "Email форматы қате")]
    public string Email { get; set; } = string.Empty;
}

public class ResetPasswordViewModel
{
    [Required(ErrorMessage = "Email міндетті"), EmailAddress(ErrorMessage = "Email форматы қате")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Құпиясөз міндетті")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Құпиясөз кемінде 8 таңба")]
    [DataType(DataType.Password)]
    [Display(Name = "Жаңа құпиясөз")]
    public string Password { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Құпиясөздер сәйкес емес")]
    [Display(Name = "Құпиясөзді растау")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Required]
    public string Code { get; set; } = string.Empty;
}

public class LoginWith2faViewModel
{
    [Required(ErrorMessage = "Кодты енгізіңіз"), StringLength(7, MinimumLength = 6, ErrorMessage = "Код 6 саннан тұрады")]
    [Display(Name = "Аутентификатор коды")]
    public string Code { get; set; } = string.Empty;

    [Display(Name = "Бұл құрылғыны есте сақта")]
    public bool RememberMachine { get; set; }

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class LoginWithRecoveryCodeViewModel
{
    [Required(ErrorMessage = "Кодты енгізіңіз")]
    [Display(Name = "Қалпына келтіру коды")]
    public string RecoveryCode { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
}

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Қазіргі құпиясөз міндетті"), DataType(DataType.Password)]
    [Display(Name = "Қазіргі құпиясөз")]
    public string OldPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Жаңа құпиясөз міндетті")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Құпиясөз кемінде 8 таңба")]
    [DataType(DataType.Password)]
    [Display(Name = "Жаңа құпиясөз")]
    public string NewPassword { get; set; } = string.Empty;

    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Құпиясөздер сәйкес емес")]
    [Display(Name = "Жаңа құпиясөзді растау")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class EnableAuthenticatorViewModel
{
    [Required(ErrorMessage = "Кодты енгізіңіз"), StringLength(7, MinimumLength = 6, ErrorMessage = "Код 6 саннан тұрады")]
    [Display(Name = "Қолданбадағы 6 таңбалы код")]
    public string Code { get; set; } = string.Empty;

    public string SharedKey { get; set; } = string.Empty;
    public string AuthenticatorUri { get; set; } = string.Empty;
    public string? QrCodeDataUri { get; set; }
}
