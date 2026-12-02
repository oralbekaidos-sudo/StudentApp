using System.Net;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace StudentApp.Services;

public interface IAppEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default);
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

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        Directory.CreateDirectory(_folder);
        var safeTo = Regex.Replace(to, @"[^a-zA-Z0-9@._-]", "_");
        var path = Path.Combine(_folder, $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}_{safeTo}.html");
        var html = $"""
            <!doctype html><meta charset="utf-8"><title>{WebUtility.HtmlEncode(subject)}</title>
            <p><b>Кімге:</b> {WebUtility.HtmlEncode(to)}<br><b>Тақырып:</b> {WebUtility.HtmlEncode(subject)}</p><hr>
            {htmlBody}
            """;
        await File.WriteAllTextAsync(path, html, ct);
        _logger.LogInformation("Хат файлға жазылды (SMTP бапталмаған): {Path}", path);
    }
}

public class SmtpEmailSender : IAppEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IConfiguration config, ILogger<SmtpEmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendAsync(string to, string subject, string htmlBody, CancellationToken ct = default)
    {
        var s = _config.GetSection("Email:Smtp");
        using var client = new SmtpClient(s["Host"], s.GetValue("Port", 587))
        {
            EnableSsl = s.GetValue("EnableSsl", true),
            Credentials = string.IsNullOrEmpty(s["User"]) ? null : new NetworkCredential(s["User"], s["Password"])
        };
        using var message = new MailMessage(s["From"] ?? s["User"] ?? "noreply@studentapp.local", to, subject, htmlBody)
        {
            IsBodyHtml = true
        };
        await client.SendMailAsync(message, ct);
        _logger.LogInformation("Хат жіберілді: {To} «{Subject}»", to, subject);
    }
}
