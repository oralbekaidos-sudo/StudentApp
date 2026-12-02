using Microsoft.AspNetCore.Mvc.Rendering;
using StudentApp.Models;

namespace StudentApp.ViewModels;

public class StudentListFilter
{
    public string? SearchString { get; set; }
    public int? FacultyId { get; set; }
    public int? SpecialtyId { get; set; }
    public int? GroupId { get; set; }
    public int? Course { get; set; }
    public bool Archived { get; set; }
    public string? Sort { get; set; }       // name | name_desc | group | course | course_desc
    public int PageNumber { get; set; } = 1;

    /// <summary>Сілтемелерде сүзгіні сақтау үшін (asp-all-route-data).</summary>
    public Dictionary<string, string> ToRoute(int? page = null, string? sort = null)
    {
        var d = new Dictionary<string, string>();
        if (!string.IsNullOrEmpty(SearchString)) d["searchString"] = SearchString;
        if (FacultyId is not null) d["facultyId"] = FacultyId.Value.ToString();
        if (SpecialtyId is not null) d["specialtyId"] = SpecialtyId.Value.ToString();
        if (GroupId is not null) d["groupId"] = GroupId.Value.ToString();
        if (Course is not null) d["course"] = Course.Value.ToString();
        if (Archived) d["archived"] = "true";
        var s = sort ?? Sort;
        if (!string.IsNullOrEmpty(s)) d["sort"] = s;
        d["pageNumber"] = (page ?? PageNumber).ToString();
        return d;
    }

    public bool HasAnyFilter => !string.IsNullOrEmpty(SearchString) || FacultyId is not null ||
                                SpecialtyId is not null || GroupId is not null || Course is not null;
}

public class StudentListViewModel
{
    public IReadOnlyList<Student> Items { get; init; } = Array.Empty<Student>();
    public StudentListFilter Filter { get; init; } = new();
    public int PageNumber { get; init; }
    public int PageSize { get; init; }
    public int TotalCount { get; init; }

    public SelectList? Faculties { get; init; }
    public SelectList? Specialties { get; init; }
    public SelectList? Groups { get; init; }

    public string? SearchString => Filter.SearchString;
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public bool HasPrevious => PageNumber > 1;
    public bool HasNext => PageNumber < TotalPages;
    public int FirstItemNumber => TotalCount == 0 ? 0 : (PageNumber - 1) * PageSize + 1;
    public int LastItemNumber => Math.Min(PageNumber * PageSize, TotalCount);
}

public class ArchiveViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? GroupName { get; set; }

    [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "Себебін таңдаңыз")]
    [System.ComponentModel.DataAnnotations.Display(Name = "Себебі")]
    public string Reason { get; set; } = string.Empty;

    public static readonly string[] Reasons = { "Бітірді", "Оқудан шығарылды", "Академиялық демалыс", "Басқа оқу орнына ауысты" };
}

public class ImportViewModel
{
    [System.ComponentModel.DataAnnotations.Display(Name = "Файл (.xlsx немесе .csv)")]
    public IFormFile? File { get; set; }

    [System.ComponentModel.DataAnnotations.Display(Name = "Қате жолдарды өткізіп, дұрыстарын қосу")]
    public bool SkipInvalid { get; set; }

    public StudentApp.Services.ImportResult? Result { get; set; }
}
