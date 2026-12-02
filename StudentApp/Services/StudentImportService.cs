using System.ComponentModel.DataAnnotations;
using System.Text;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;

namespace StudentApp.Services;

public sealed record ImportRow(int RowNumber, string LastName, string FirstName, string? Email, string GroupName);
public sealed record ImportIssue(int RowNumber, string Message);

public sealed class ImportResult
{
    public int TotalRows { get; init; }
    public int Imported { get; set; }
    public List<ImportIssue> Issues { get; } = new();
    public bool Aborted { get; set; }
}

/// <summary>CSV / XLSX файлынан жолдарды оқу (дерекқорсыз — unit-тест үшін бөлек).</summary>
public static class StudentFileParser
{
    public const int MaxRows = 5000;

    private static readonly string[] LastNameHeaders = { "тегі", "lastname", "last name", "фамилия" };
    private static readonly string[] FirstNameHeaders = { "аты", "firstname", "first name", "имя" };
    private static readonly string[] EmailHeaders = { "email", "e-mail", "почта", "пошта" };
    private static readonly string[] GroupHeaders = { "топ", "group", "группа" };

    public static List<ImportRow> Parse(Stream stream, string fileName, List<ImportIssue> issues)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var table = ext switch
        {
            ".xlsx" => ReadXlsx(stream),
            ".csv" or ".txt" => ReadCsv(DecodeText(stream)),
            _ => throw new InvalidDataException("Тек .xlsx немесе .csv файлдары қолдау табады.")
        };
        return MapRows(table, issues);
    }

    public static List<ImportRow> MapRows(List<string[]> table, List<ImportIssue> issues)
    {
        var result = new List<ImportRow>();
        if (table.Count == 0) { issues.Add(new ImportIssue(0, "Файл бос.")); return result; }

        var header = table[0].Select(h => h.Trim().ToLowerInvariant()).ToArray();
        int Find(string[] names) => Array.FindIndex(header, h => names.Contains(h));
        int iLast = Find(LastNameHeaders), iFirst = Find(FirstNameHeaders), iEmail = Find(EmailHeaders), iGroup = Find(GroupHeaders);
        if (iLast < 0 || iFirst < 0 || iGroup < 0)
        {
            issues.Add(new ImportIssue(1, "Тақырып жолында «Тегі», «Аты», «Топ» бағандары болуы керек (Email — міндетті емес)."));
            return result;
        }

        if (table.Count - 1 > MaxRows)
        {
            issues.Add(new ImportIssue(0, "Бір файлда ең көбі 5000 жол болуы мүмкін."));
            return result;
        }

        for (var r = 1; r < table.Count; r++)
        {
            var cells = table[r];
            string Cell(int i) => i >= 0 && i < cells.Length ? cells[i].Trim() : "";
            if (cells.All(string.IsNullOrWhiteSpace)) continue; // бос жол
            var email = Cell(iEmail);
            result.Add(new ImportRow(r + 1, Cell(iLast), Cell(iFirst), email.Length == 0 ? null : email, Cell(iGroup)));
        }
        return result;
    }

    public static string DecodeText(Stream stream)
    {
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        var bytes = ms.ToArray();
        try
        {
            // BOM болса UTF-8 BOM алынып тасталады; жарамсыз UTF-8 болса ерекшелік шығады
            var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            return text.TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            // Орыс тілді Excel CSV-ны көбіне Windows-1251 кодтауында сақтайды
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(1251).GetString(bytes);
        }
    }

    /// <summary>RFC 4180 CSV: тырнақшадағы бөлгіш пен жаңа жол, "" — тырнақша. Бөлгіш (; , таб) өздігінен анықталады.</summary>
    public static List<string[]> ReadCsv(string text)
    {
        var firstLine = text.Split('\n', 2)[0];
        var delimiter = new[] { ';', ',', '\t' }.OrderByDescending(d => firstLine.Count(c => c == d)).First();

        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(c);
            }
            else if (c == '"') inQuotes = true;
            else if (c == delimiter) { row.Add(field.ToString()); field.Clear(); }
            else if (c == '\n' || c == '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                rows.Add(row.ToArray()); row.Clear();
            }
            else field.Append(c);
        }
        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row.ToArray());
        }
        return rows;
    }

    private static List<string[]> ReadXlsx(Stream stream)
    {
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var used = ws.RangeUsed();
        var rows = new List<string[]>();
        if (used is null) return rows;
        var lastCol = used.LastColumn().ColumnNumber();
        foreach (var r in ws.RowsUsed())
        {
            if (rows.Count > MaxRows + 1) break;
            rows.Add(Enumerable.Range(1, lastCol).Select(c => r.Cell(c).GetFormattedString()).ToArray());
        }
        return rows;
    }
}

public class StudentImportService
{
    private readonly AppDbContext _db;
    private readonly ILogger<StudentImportService> _logger;
    private readonly Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? _t;

    public StudentImportService(AppDbContext db, ILogger<StudentImportService> logger, Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? t = null)
    {
        _db = db;
        _logger = logger;
        _t = t;
    }

    // Аударма: localizer болмаса (unit-тест), қазақша мәтін форматталып қайтарылады
    private string Tr(string key, params object[] args)
        => _t is null ? string.Format(key, args) : _t[key, args].Value;


    /// <param name="skipInvalid">true — дұрыс жолдар қосылады, қателері өткізіледі; false — бір қате болса ештеңе қосылмайды.</param>
    public async Task<ImportResult> ImportAsync(Stream stream, string fileName, bool skipInvalid, CancellationToken ct = default)
    {
        var issues = new List<ImportIssue>();
        List<ImportRow> rows;
        try
        {
            rows = StudentFileParser.Parse(stream, fileName, issues);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or FormatException
                                     or DocumentFormat.OpenXml.Packaging.OpenXmlPackageException)
        {
            var failed = new ImportResult { Aborted = true };
            failed.Issues.Add(new ImportIssue(0, ex is InvalidDataException ? Tr(ex.Message) : Tr("Файлды оқу мүмкін болмады (бүлінген немесе қате формат).")));
            return failed;
        }

        var result = new ImportResult { TotalRows = rows.Count };
        result.Issues.AddRange(issues.Select(i => i with { Message = Tr(i.Message) })); // парсер хабарламалары — аударма кілттері
        if (issues.Count > 0 && rows.Count == 0) { result.Aborted = true; return result; }

        var groups = await _db.Groups.AsNoTracking().ToDictionaryAsync(g => g.Name.ToUpperInvariant(), g => g.Id, ct);
        var existingEmails = (await _db.Students.Where(s => s.Email != null).Select(s => s.Email!).ToListAsync(ct))
            .Select(e => e.ToUpperInvariant()).ToHashSet();
        var emailCheck = new EmailAddressAttribute();
        var seenInFile = new HashSet<string>();

        var valid = new List<Student>();
        foreach (var row in rows)
        {
            var error = row switch
            {
                _ when row.LastName.Length is < 2 or > 50 => Tr("Тегі 2–50 таңба болуы керек"),
                _ when row.FirstName.Length is < 2 or > 50 => Tr("Аты 2–50 таңба болуы керек"),
                _ when !groups.ContainsKey(row.GroupName.ToUpperInvariant()) => Tr("«{0}» тобы жүйеде жоқ", row.GroupName),
                _ when row.Email is not null && (row.Email.Length > 256 || !emailCheck.IsValid(row.Email)) => Tr("Email форматы қате: {0}", row.Email),
                _ when row.Email is not null && existingEmails.Contains(row.Email.ToUpperInvariant()) => Tr("Бұл email бұрыннан бар: {0}", row.Email),
                _ when row.Email is not null && !seenInFile.Add(row.Email.ToUpperInvariant()) => Tr("Email файлда қайталанады: {0}", row.Email),
                _ => null
            };
            if (error is not null)
            {
                result.Issues.Add(new ImportIssue(row.RowNumber, error));
                continue;
            }
            valid.Add(new Student
            {
                LastName = row.LastName,
                FirstName = row.FirstName,
                Email = row.Email,
                GroupId = groups[row.GroupName.ToUpperInvariant()]
            });
        }

        if (result.Issues.Count > 0 && !skipInvalid)
        {
            result.Aborted = true;
            return result;
        }

        _db.Students.AddRange(valid);
        await _db.SaveChangesAsync(ct);
        result.Imported = valid.Count;
        _logger.LogInformation("Импорт: {Imported}/{Total} студент қосылды ({File})", valid.Count, rows.Count, fileName);
        return result;
    }
}
