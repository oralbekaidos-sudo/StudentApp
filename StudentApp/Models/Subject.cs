using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

public class Subject
{
    public int Id { get; set; }

    [StringLength(20)]
    [Display(Name = "Коды")]
    public string? Code { get; set; }

    [Required(ErrorMessage = "Атауы міндетті"), StringLength(150)]
    [Display(Name = "Пән")]
    public string Name { get; set; } = string.Empty;

    [Range(1, 30, ErrorMessage = "Кредит 1-ден 30-ға дейін")]
    [Display(Name = "Кредит (ECTS)")]
    public int Credits { get; set; } = 5;
}
