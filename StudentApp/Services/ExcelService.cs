using ClosedXML.Excel;
using StudentApp.Models;

namespace StudentApp.Services;

public sealed record GradeSheetRow(string StudentName, int? Rk1, int? Rk2, int? Exam, GradeResult Result);

/// <summary>Excel (.xlsx) файлдарын жасау. ClosedXML мәнді әрқашан мәтін/сан ретінде жазады, формула ретінде емес.</summary>
public static class ExcelService
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

    public static byte[] StudentsWorkbook(IEnumerable<Student> students, Func<string, string>? t = null)
    {
        t ??= x => x;
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(SheetName(t("Студенттер")));
        string[] headers = { "№", t("Тегі"), t("Аты"), "Email", t("Топ"), t("Курс"), t("Мамандық"), t("Факультет"), t("Мәртебе") };
        WriteHeader(ws, headers);

        var row = 2;
        foreach (var s in students)
        {
            ws.Cell(row, 1).Value = row - 1;
            ws.Cell(row, 2).Value = s.LastName;
            ws.Cell(row, 3).Value = s.FirstName;
            ws.Cell(row, 4).Value = s.Email ?? "";
            ws.Cell(row, 5).Value = s.Group?.Name ?? "";
            ws.Cell(row, 6).Value = s.Group?.Course ?? 0;
            ws.Cell(row, 7).Value = s.Group?.Specialty?.Name ?? "";
            ws.Cell(row, 8).Value = s.Group?.Specialty?.Faculty?.Name ?? "";
            ws.Cell(row, 9).Value = s.IsArchived ? $"{t("Мұрағат")}: {t(s.ArchiveReason ?? "")}" : t("Белсенді");
            row++;
        }
        return Finish(wb, ws);
    }

    public static byte[] ImportTemplate(Func<string, string>? t = null)
    {
        t ??= x => x;
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(SheetName(t("Студенттер")));
        // Тақырыптарды импорт парсері үш тілде де таниды (Тегі/Фамилия/Last name т.б.)
        WriteHeader(ws, new[] { t("Тегі"), t("Аты"), "Email", t("Топ") });
        ws.Cell(2, 1).Value = "Ахметов";
        ws.Cell(2, 2).Value = "Ерлан";
        ws.Cell(2, 3).Value = "erlan.akhmetov@example.kz";
        ws.Cell(2, 4).Value = "ИСК243";
        ws.Cell(4, 1).Value = t("Email міндетті емес. Топ атауы жүйеде бар топпен дәл сәйкес болуы керек.");
        ws.Cell(4, 1).Style.Font.Italic = true;
        return Finish(wb, ws);
    }

    public static byte[] GradeSheet(TeachingAssignment a, IEnumerable<GradeSheetRow> rows, Func<string, string>? t = null)
    {
        t ??= x => x;
        using var wb = new XLWorkbook();
        var ws = wb.AddWorksheet(SheetName(t("Ведомость")));
        ws.Cell(1, 1).Value = t("Бағалау ведомосі");
        ws.Cell(1, 1).Style.Font.Bold = true;
        ws.Cell(1, 1).Style.Font.FontSize = 14;
        ws.Cell(2, 1).Value = $"{t("Пән:")} {a.Subject?.Name} ({string.Format(t("{0} кредит"), a.Subject?.Credits)})";
        ws.Cell(3, 1).Value = $"{t("Топ:")} {a.Group?.Name} · {t("Оқу жылы:")} {a.AcademicYear}, {string.Format(t("{0}-семестр"), a.Semester)}";
        ws.Cell(4, 1).Value = $"{t("Оқытушы:")} {a.Teacher?.FullName}";

        const int headerRow = 6;
        string[] headers = { "№", t("Студент"), t("РК1"), t("РК2"), t("Жіберу рейтингі"), t("Емтихан"), t("Қорытынды"), t("Әріп"), t("GPA балы"), t("Мәртебе") };
        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(headerRow, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#DBE4F3");
        }

        var r = headerRow + 1;
        foreach (var row in rows)
        {
            ws.Cell(r, 1).Value = r - headerRow;
            ws.Cell(r, 2).Value = row.StudentName;
            SetNullable(ws.Cell(r, 3), row.Rk1);
            SetNullable(ws.Cell(r, 4), row.Rk2);
            SetNullable(ws.Cell(r, 5), row.Result.AdmissionRating);
            SetNullable(ws.Cell(r, 6), row.Exam);
            SetNullable(ws.Cell(r, 7), row.Result.Final);
            ws.Cell(r, 8).Value = row.Result.Letter;
            SetNullable(ws.Cell(r, 9), row.Result.Points);
            ws.Cell(r, 10).Value = t(row.Result.StatusText);
            r++;
        }
        ws.Range(headerRow, 1, Math.Max(headerRow, r - 1), headers.Length).Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        ws.Range(headerRow, 1, Math.Max(headerRow, r - 1), headers.Length).Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        ws.Cell(r + 1, 2).Value = t("Оқытушы қолы:") + " ____________________";
        ws.Columns().AdjustToContents();
        return Save(wb);
    }

    // Excel парақ атауы: ең көбі 31 таңба, : \\ / ? * [ ] таңбаларынсыз
    private static string SheetName(string name)
    {
        foreach (var c in new[] { ':', '\\', '/', '?', '*', '[', ']' }) name = name.Replace(c, ' ');
        return name.Length > 31 ? name[..31] : name;
    }

    private static void SetNullable(IXLCell cell, double? v) { if (v is not null) cell.Value = v.Value; }
    private static void SetNullable(IXLCell cell, int? v) { if (v is not null) cell.Value = v.Value; }

    private static void WriteHeader(IXLWorksheet ws, string[] headers)
    {
        for (var i = 0; i < headers.Length; i++)
        {
            var c = ws.Cell(1, i + 1);
            c.Value = headers[i];
            c.Style.Font.Bold = true;
            c.Style.Fill.BackgroundColor = XLColor.FromHtml("#DBE4F3");
        }
    }

    private static byte[] Finish(XLWorkbook wb, IXLWorksheet ws)
    {
        ws.SheetView.FreezeRows(1);
        ws.Columns().AdjustToContents();
        return Save(wb);
    }

    private static byte[] Save(XLWorkbook wb)
    {
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
