using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using StudentApp.Models;

namespace StudentApp.Services;

/// <summary>
/// Нағыз PDF ведомость (QuestPDF). Қазақ әріптері (ә, ғ, қ, ң, ө, ұ, ү, һ, і) үшін жүйедегі Arial/DejaVu
/// қаріптері қолданылады — Docker образына fonts-dejavu орнатылады.
/// Лицензия: QuestPDF Community (жеке тұлғалар, коммерциялық емес ұйымдар, жылдық табысы $1M-нан аз компаниялар үшін тегін).
/// </summary>
public static class PdfService
{
    public const string ContentType = "application/pdf";

    // Қазақ әріптері бар жүйелік қаріптер: Windows — Arial, Linux/Docker — DejaVu Sans (fonts-dejavu-core)
    // QuestPDF 2026.9-дан бастап жүйелік қаріптер өздігінен қолданылмайды, ал жоқ қаріп атауы құжатты тоқтатады —
    // сондықтан табылған файлды тіркеп, тек соның атауын қолданамыз.
    private static readonly (string Family, string[] Files)[] FontCandidates =
    {
        ("Arial", new[] { @"C:\Windows\Fonts\arial.ttf", @"C:\Windows\Fonts\arialbd.ttf" }),
        ("DejaVu Sans", new[] { "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf" }),
        ("DejaVu Sans", new[] { "/usr/share/fonts/TTF/DejaVuSans.ttf", "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf" }),
    };

    private static readonly string? FontFamily;

    static PdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
        foreach (var (family, files) in FontCandidates)
        {
            var existing = files.Where(File.Exists).ToList();
            if (existing.Count == 0) continue;
            foreach (var path in existing)
            {
                using var stream = File.OpenRead(path);
                QuestPDF.Drawing.FontManager.RegisterFontFromStream(stream);
            }
            FontFamily = family;
            break;
        }
    }

    public static byte[] GradeSheet(TeachingAssignment a, IReadOnlyList<GradeSheetRow> rows, Func<string, string>? t = null)
    {
        t ??= x => x;
        string F(string format, object? arg) => string.Format(t(format), arg);
        var family = FontFamily ?? throw new InvalidOperationException(
            "PDF үшін қаріп табылмады: Windows-та Arial немесе Linux-та fonts-dejavu-core пакеті қажет.");

        return Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(1.5f, Unit.Centimetre);
            page.DefaultTextStyle(x => x.FontSize(10).FontFamily(family));

            page.Header().Column(col =>
            {
                col.Item().AlignCenter().Text(t("Бағалау ведомосі").ToUpper()).Bold().FontSize(15);
                col.Item().PaddingTop(8).Text(text =>
                {
                    text.Span(t("Пән:") + " ").Bold();
                    text.Span($"{a.Subject?.Name} ({F("{0} кредит", a.Subject?.Credits)})");
                });
                col.Item().Text(text =>
                {
                    text.Span(t("Топ:") + " ").Bold();
                    text.Span($"{a.Group?.Name}    ");
                    text.Span(t("Оқу жылы:") + " ").Bold();
                    text.Span($"{a.AcademicYear}, {F("{0}-семестр", a.Semester)}");
                });
                col.Item().Text(text =>
                {
                    text.Span(t("Оқытушы:") + " ").Bold();
                    text.Span(a.Teacher?.FullName ?? "");
                });
            });

            page.Content().PaddingTop(12).Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    c.ConstantColumn(24);   // №
                    c.RelativeColumn(4);    // Студент
                    c.RelativeColumn();     // РК1
                    c.RelativeColumn();     // РК2
                    c.RelativeColumn();     // ЖР
                    c.RelativeColumn();     // Емтихан
                    c.RelativeColumn();     // Қорытынды
                    c.RelativeColumn();     // Әріп
                    c.RelativeColumn();     // GPA
                });

                IContainer Head(IContainer x) => x.Border(0.5f).Background(Colors.Grey.Lighten3).Padding(3).AlignCenter().AlignMiddle();
                IContainer Cell(IContainer x) => x.Border(0.5f).Padding(3).AlignMiddle();

                table.Header(h =>
                {
                    foreach (var title in new[] { "№", t("Студенттің аты-жөні"), t("РК1"), t("РК2"), t("ЖР"), t("Емтихан"), t("Қорытынды"), t("Әріп"), "GPA" })
                        h.Cell().Element(Head).Text(title).Bold().FontSize(9);
                });

                var n = 1;
                foreach (var r in rows)
                {
                    table.Cell().Element(Cell).AlignCenter().Text(n++.ToString());
                    table.Cell().Element(Cell).Text(r.StudentName);
                    table.Cell().Element(Cell).AlignCenter().Text(r.Rk1?.ToString() ?? "");
                    table.Cell().Element(Cell).AlignCenter().Text(r.Rk2?.ToString() ?? "");
                    table.Cell().Element(Cell).AlignCenter().Text(r.Result.AdmissionRating?.ToString("0.#") ?? "");
                    table.Cell().Element(Cell).AlignCenter().Text(r.Exam?.ToString() ?? "");
                    table.Cell().Element(Cell).AlignCenter().Text(r.Result.Final?.ToString("0.#") ?? "");
                    var letter = table.Cell().Element(Cell).AlignCenter().Text(r.Result.Letter).Bold();
                    if (r.Result.Letter == "F") letter.FontColor(Colors.Red.Darken2);
                    table.Cell().Element(Cell).AlignCenter().Text(r.Result.Points?.ToString("0.00") ?? "");
                }
            });

            page.Footer().Column(col =>
            {
                col.Item().PaddingTop(24).Row(row =>
                {
                    row.RelativeItem().Text($"{t("Оқытушы қолы:")} ____________________ / {a.Teacher?.FullName} /");
                    row.ConstantItem(140).AlignRight().Text($"{t("Күні:")} {DateTime.Today:dd.MM.yyyy}");
                });
                col.Item().PaddingTop(6).AlignCenter().Text(x =>
                {
                    x.CurrentPageNumber();
                    x.Span(" / ");
                    x.TotalPages();
                });
            });
        })).GeneratePdf();
    }
}
