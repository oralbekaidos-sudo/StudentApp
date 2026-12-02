using System.ComponentModel.DataAnnotations;

namespace StudentApp.Models;

// "Group" SQL-де резервтелген сөз болғандықтан класс StudyGroup деп аталды (кесте: Groups)
public class StudyGroup
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Атауы міндетті"), StringLength(20)]
    [Display(Name = "Топ")]
    public string Name { get; set; } = string.Empty;

    [Range(1, 6, ErrorMessage = "Курс 1-ден 6-ға дейін")]
    [Display(Name = "Курс")]
    public int Course { get; set; } = 1;

    [Display(Name = "Мамандық")]
    public int SpecialtyId { get; set; }
    public Specialty? Specialty { get; set; }

    public List<Student> Students { get; set; } = new();
}
