using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace StudentApp.Services;

public interface IAppEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);

    /// <summary>Көп алушыға бір хат (алушылар бір-бірінің адресін көрмейді — BCC).</summary>
    Task SendBulkAsync(IReadOnlyCollection<string> recipients, string subject, string htmlBody, CancellationToken ct = default);
}

/// <summary>
/// Development үшін: хаттар жіберілмейді, App_Data/mail-outbox бумасына .html файл болып жазылады.
/// Email:Smtp:Host бапталса, оның орнына SmtpEmailSender қолданылады.
/// </summary>
public class FileEmailSender : IAppEmailSender
{
    private readonly string _folder;
    private readonly ILogger<FileEmailSender> _logger;

    public FileEmailSender(IWebHostEnvironment env, ILogger<FileEmailSender> logger)
    {
        _folder = Path.Combine(env.ContentRootPath, "App_Data", "mail-outbox");
        _logger = logger;
    }

    public Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
        => WriteAsync(to, to, subject, htmlBody, ct);

    public Task SendBulkAsync(IReadOnlyCollection<string> recipients, string subject, string htmlBody, CancellationToken ct = default)
        => recipients.Count == 0 ? Task.CompletedTask
            : WriteAsync($"bulk-{recipients.Count}", string.Join(", ", recipients), subject, htmlBody, ct);

    private async Task WriteAsync(string fileTag, string to, string subject, string htmlBody, CancellationToken ct)
    {
        Directory.CreateDirectory(_folder);
        var safe = Regex.Replace(fileTag, @"[^a-zA-Z0-9@._-]", "_");
        var path = Path.Combine(_folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}_{safe}.html");
        // Әзірлеушіге арналған файл (пайдаланушыға жіберілмейді)
        var html = $"""
            <!doctype html><meta charset="utf-8"><title>{WebUtility.HtmlEncode(subject)}</title>
            <p><b>To:</b> {WebUtility.HtmlEncode(to)}<br><b>Subject:</b> {WebUtility.HtmlEncode(subject)}</p><hr>
            {htmlBody}
            """;
        await File.WriteAllTextAsync(path, html, ct);
        _logger.LogInformation("Хат файлға жазылды (SMTP бапталмаған): {Path}", path);
    }
}

public class SmtpEmailSender : IAppEmailSender
{
    private const int BatchSize = 50; // көп SMTP сервер бір хаттағы алушылар санын шектейді

    private readonly IConfiguration _config;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration config, ILogger<SmtpEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        using var client = CreateClient();
        using var message = new MailMessage(From(), to, subject, htmlBody) { IsBodyHtml = true };
        await client.SendMailAsync(message, ct);
        _logger.LogInformation("Хат жіберілді: {To} «{Subject}»", to, subject);
    }

    public async Task SendBulkAsync(IReadOnlyCollection<string> recipients, string subject, string htmlBody, CancellationToken ct = default)
    {
        if (recipients.Count == 0) return;
        using var client = CreateClient();
        foreach (var batch in recipients.Chunk(BatchSize))
        {
            using var message = new MailMessage { From = new MailAddress(From()), Subject = subject, Body = htmlBody, IsBodyHtml = true };
            message.To.Add(From()); // "Кімге" — жіберушінің өзі, нақты алушылар — жасырын көшірмеде
            foreach (var r in batch) message.Bcc.Add(r);
            await client.SendMailAsync(message, ct);
        }
        _logger.LogInformation("Жаппай хат жіберілді: {Count} алушы «{Subject}»", recipients.Count, subject);
    }

    private SmtpClient CreateClient()
    {
        var s = _config.GetSection("Email:Smtp");
        return new SmtpClient(s["Host"], s.GetValue("Port", 587))
        {
            EnableSsl = s.GetValue("EnableSsl", true),
            Credentials = string.IsNullOrEmpty(s["User"]) ? null : new NetworkCredential(s["User"], s["Password"])
        };
    }

    private string From()
    {
        var s = _config.GetSection("Email:Smtp");
        return !string.IsNullOrWhiteSpace(s["From"]) ? s["From"]!
             : !string.IsNullOrWhiteSpace(s["User"]) ? s["User"]! : "noreply@studentapp.local";
    }
}
