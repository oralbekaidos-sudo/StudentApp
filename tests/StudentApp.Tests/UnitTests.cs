using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging.Abstractions;
using StudentApp.Services;

namespace StudentApp.Tests;

public class GradeCalculatorTests
{
    [Theory]
    [InlineData(100, 100, 100, 100.0, "A", 4.0)]
    [InlineData(90, 90, 90, 90.0, "A-", 3.67)]
    [InlineData(80, 70, 60, 69.0, "C", 2.0)]     // ЖР 75 × 0.6 + 60 × 0.4 = 69
    [InlineData(50, 50, 50, 50.0, "D", 1.0)]
    public void Calculates_final_letter_and_points(int rk1, int rk2, int exam, double final, string letter, double points)
    {
        var r = GradeCalculator.Calculate(rk1, rk2, exam);
        Assert.Equal(GradeStatus.Passed, r.Status);
        Assert.Equal(final, r.Final);
        Assert.Equal(letter, r.Letter);
        Assert.Equal(points, r.Points);
    }

    [Fact]
    public void Admission_below_50_means_not_admitted_and_F()
    {
        var r = GradeCalculator.Calculate(40, 55, null); // ЖР 47.5
        Assert.Equal(GradeStatus.NotAdmitted, r.Status);
        Assert.Equal("F", r.Letter);
        Assert.Equal(0, r.Points);
    }

    [Fact]
    public void Exam_below_50_fails_even_if_total_is_high()
    {
        var r = GradeCalculator.Calculate(100, 100, 49); // 60 + 19.6 = 79.6, бірақ емтихан < 50
        Assert.Equal(GradeStatus.ExamFailed, r.Status);
        Assert.Equal("F", r.Letter);
    }

    [Fact]
    public void Missing_values_are_incomplete()
    {
        Assert.Equal(GradeStatus.Incomplete, GradeCalculator.Calculate(80, null, null).Status);
        Assert.Equal(GradeStatus.Incomplete, GradeCalculator.Calculate(80, 90, null).Status);
    }

    [Theory]
    [InlineData(94.5, "A")]   // 94.5 → 95 (AwayFromZero)
    [InlineData(94.4, "A-")]
    [InlineData(49.6, "D")]   // 49.6 → 50
    [InlineData(0, "F")]
    public void Letter_scale_boundaries(double score, string letter)
        => Assert.Equal(letter, GradeCalculator.ToLetter(score).Letter);

    [Fact]
    public void Gpa_is_credit_weighted_and_ignores_incomplete()
    {
        var a = GradeCalculator.Calculate(100, 100, 100);  // 4.0 × 5 кредит
        var c = GradeCalculator.Calculate(66, 66, 64);     // ~65.2 → C (2.0) × 3 кредит
        var incomplete = GradeCalculator.Calculate(90, null, null);
        var gpa = GradeCalculator.Gpa(new[] { (a, 5), (c, 3), (incomplete, 10) });
        Assert.Equal(Math.Round((4.0 * 5 + 2.0 * 3) / 8, 2), gpa);
        Assert.Null(GradeCalculator.Gpa(new[] { (incomplete, 5) }));
    }
}

public class ScheduleTests
{
    [Theory]
    [InlineData("08:30", "09:20", "09:00", "09:50", true)]
    [InlineData("08:30", "09:20", "09:20", "10:10", false)] // шекаралас — қақтығыс емес
    [InlineData("10:00", "11:00", "08:00", "12:00", true)]  // толық ішінде
    [InlineData("08:00", "08:50", "09:00", "09:50", false)]
    public void Overlap_detection(string s1, string e1, string s2, string e2, bool expected)
        => Assert.Equal(expected, ScheduleService.Overlaps(TimeOnly.Parse(s1), TimeOnly.Parse(e1), TimeOnly.Parse(s2), TimeOnly.Parse(e2)));

    [Theory]
    [InlineData(2026, 9, 1, "2026-2027", 1)]
    [InlineData(2027, 1, 15, "2026-2027", 1)]
    [InlineData(2027, 3, 1, "2026-2027", 2)]
    [InlineData(2027, 8, 31, "2026-2027", 2)]
    public void Academic_year_and_semester(int y, int m, int d, string year, int semester)
    {
        var date = new DateTime(y, m, d);
        Assert.Equal(year, Lookups.CurrentAcademicYear(date));
        Assert.Equal(semester, Lookups.CurrentSemester(date));
    }
}

public class ImportParserTests
{
    [Fact]
    public void Csv_semicolon_with_quotes_and_bom()
    {
        var csv = "﻿Тегі;Аты;Email;Топ\r\n\"Ахметов; кіші\";Ерлан;e@x.kz;ИСК243\r\nСеріков;\"Ай\"\"гүл\";;ВТ241\r\n\r\n";
        var issues = new List<ImportIssue>();
        var rows = StudentFileParser.Parse(new MemoryStream(Encoding.UTF8.GetBytes(csv)), "s.csv", issues);
        Assert.Empty(issues);
        Assert.Equal(2, rows.Count);
        Assert.Equal("Ахметов; кіші", rows[0].LastName);
        Assert.Equal("e@x.kz", rows[0].Email);
        Assert.Equal("Ай\"гүл", rows[1].FirstName);
        Assert.Null(rows[1].Email);
        Assert.Equal(3, rows[1].RowNumber);
    }

    [Fact]
    public void Csv_comma_with_russian_headers_in_windows1251()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var bytes = Encoding.GetEncoding(1251).GetBytes("Фамилия,Имя,Группа\nИванов,Пётр,ПИ231\n");
        var issues = new List<ImportIssue>();
        var rows = StudentFileParser.Parse(new MemoryStream(bytes), "s.csv", issues);
        Assert.Single(rows);
        Assert.Equal("Иванов", rows[0].LastName);
        Assert.Equal("ПИ231", rows[0].GroupName);
    }

    [Fact]
    public void Missing_required_header_is_reported()
    {
        var issues = new List<ImportIssue>();
        var rows = StudentFileParser.MapRows(new List<string[]> { new[] { "Тегі", "Аты" }, new[] { "A", "B" } }, issues);
        Assert.Empty(rows);
        Assert.Single(issues);
    }

    [Fact]
    public void Unsupported_extension_throws()
        => Assert.Throws<InvalidDataException>(() => StudentFileParser.Parse(new MemoryStream(), "s.pdf", new List<ImportIssue>()));
}

public class AvatarValidationTests
{
    private sealed class FakeEnv : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Testing";
    }

    private static IFormFile File(byte[] bytes, string name, string contentType)
        => new FormFile(new MemoryStream(bytes), 0, bytes.Length, "Avatar", name) { Headers = new HeaderDictionary(), ContentType = contentType };

    private static readonly byte[] Png = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };
    private static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0 };
    private readonly AvatarStorage _storage = new(new FakeEnv(), NullLogger<AvatarStorage>.Instance);

    [Fact] public async Task Valid_png_passes() => Assert.Null(await _storage.ValidateAsync(File(Png, "a.png", "image/png")));
    [Fact] public async Task Jpeg_with_nonstandard_content_type_passes() => Assert.Null(await _storage.ValidateAsync(File(Jpeg, "a.jpg", "image/jpg")));
    [Fact] public async Task Text_renamed_to_png_is_rejected() => Assert.NotNull(await _storage.ValidateAsync(File(Encoding.UTF8.GetBytes("hello world!"), "a.png", "image/png")));
    [Fact] public async Task Html_extension_is_rejected() => Assert.NotNull(await _storage.ValidateAsync(File(Png, "a.html", "text/html")));
    [Fact] public async Task Content_type_mismatch_is_rejected() => Assert.NotNull(await _storage.ValidateAsync(File(Png, "a.png", "image/jpeg")));
    [Fact] public async Task Too_large_is_rejected() => Assert.NotNull(await _storage.ValidateAsync(File(new byte[AvatarStorage.MaxBytes + 1], "a.png", "image/png")));
}
