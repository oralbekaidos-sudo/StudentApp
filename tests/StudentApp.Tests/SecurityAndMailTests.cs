using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;

namespace StudentApp.Tests;

/// <summary>RFC 6238 TOTP (SHA1, 30 с, 6 сан) — Google/Microsoft Authenticator есептейтін код.</summary>
internal static class Totp
{
    public static string Code(string base32Key, DateTimeOffset? at = null)
    {
        var key = Base32Decode(base32Key);
        var counter = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() / 30;
        var msg = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(msg);
        var hash = HMACSHA1.HashData(key, msg);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (binary % 1_000_000).ToString("D6");
    }

    private static byte[] Base32Decode(string s)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        s = s.TrimEnd('=').ToUpperInvariant();
        var bytes = new List<byte>();
        int buffer = 0, bits = 0;
        foreach (var c in s)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
        }
        return bytes.ToArray();
    }
}

public class TwoFactorTests : IClassFixture<AppFactory>
{
    private const string Email = "twofa@test.local";
    private readonly AppFactory _factory;
    private static string? _key;
    private static readonly SemaphoreSlim Lock = new(1, 1);

    public TwoFactorTests(AppFactory factory) => _factory = factory;

    private async Task<string> EnsureUserWith2faAsync()
    {
        await Lock.WaitAsync();
        try
        {
            if (_key is not null) return _key;
            using var scope = _factory.Services.CreateScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = Email, Email = Email, EmailConfirmed = true, FirstName = "Two", LastName = "Factor" };
            Assert.True((await users.CreateAsync(user, AppFactory.Password)).Succeeded);
            await users.AddToRoleAsync(user, IdentitySeeder.StudentRole);
            await users.ResetAuthenticatorKeyAsync(user);
            _key = await users.GetAuthenticatorKeyAsync(user);
            await users.SetTwoFactorEnabledAsync(user, true);
            return _key!;
        }
        finally { Lock.Release(); }
    }

    private static string Token(string html)
        => Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;

    [Fact]
    public async Task Mvc_login_requires_authenticator_code()
    {
        var key = await EnsureUserWith2faAsync();
        var c = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var html = await c.GetStringAsync("/Account/Login");
        var res = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = Email, ["Password"] = AppFactory.Password, ["__RequestVerificationToken"] = Token(html)
        }));
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("LoginWith2fa", res.Headers.Location!.ToString());

        // Пароль дұрыс, бірақ код әлі енгізілмеген — қорғалған бетке кіруге болмайды
        var blocked = await c.GetAsync("/My");
        Assert.Equal(HttpStatusCode.Redirect, blocked.StatusCode);
        Assert.Contains("/Account/Login", blocked.Headers.Location!.ToString());

        // Қате код
        html = await c.GetStringAsync(res.Headers.Location!.ToString());
        var wrong = await c.PostAsync("/Account/LoginWith2fa", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Code"] = "000000", ["RememberMe"] = "false", ["__RequestVerificationToken"] = Token(html)
        }));
        Assert.Equal(HttpStatusCode.OK, wrong.StatusCode); // форма қайта көрсетіледі

        // Дұрыс код (телефондағы қолданба есептейтіндей)
        html = await wrong.Content.ReadAsStringAsync();
        var ok = await c.PostAsync("/Account/LoginWith2fa", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Code"] = Totp.Code(key), ["RememberMe"] = "false", ["__RequestVerificationToken"] = Token(html)
        }));
        Assert.Equal(HttpStatusCode.Redirect, ok.StatusCode);
        Assert.DoesNotContain("Login", ok.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/My")).StatusCode);
    }

    [Fact]
    public async Task Api_token_requires_two_factor_code()
    {
        var key = await EnsureUserWith2faAsync();
        var c = _factory.CreateClient();

        var noCode = await c.PostAsJsonAsync("/api/v1/auth/token", new { email = Email, password = AppFactory.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, noCode.StatusCode);
        Assert.Contains("twoFactorCode", await noCode.Content.ReadAsStringAsync());

        var withCode = await c.PostAsJsonAsync("/api/v1/auth/token",
            new { email = Email, password = AppFactory.Password, twoFactorCode = Totp.Code(key) });
        Assert.Equal(HttpStatusCode.OK, withCode.StatusCode);
        var json = await withCode.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrEmpty(json.GetProperty("accessToken").GetString()));
    }
}

public class LocalizationTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _factory;
    public LocalizationTests(AppFactory factory) => _factory = factory;

    [Theory]
    [InlineData("kk-KZ", "Жүйеге кіру", "Құпиясөзді ұмыттыңыз ба?")]
    [InlineData("ru-RU", "Вход в систему", "Забыли пароль?")]
    [InlineData("en-US", "Sign in", "Forgot your password?")]
    public async Task Login_page_is_translated(string culture, string heading, string link)
    {
        var html = await _factory.CreateClient().GetStringAsync($"/Account/Login?culture={culture}&ui-culture={culture}");
        Assert.Contains(heading, html);
        Assert.Contains(link, html);
    }

    [Fact]
    public async Task Validation_messages_are_translated()
    {
        var c = _factory.CreateClient();
        var html = await c.GetStringAsync("/Account/Register?culture=en-US&ui-culture=en-US");
        // [Required(ErrorMessage = "Email міндетті")] → клиенттік валидация атрибутында ағылшынша
        Assert.Contains("Email is required", html);
        Assert.Contains("Confirm password", html); // [Display(Name = "Құпиясөзді растау")]
    }
}

public class PdfTests
{
    [Fact]
    public void Grade_sheet_pdf_is_generated_with_kazakh_text()
    {
        var a = new TeachingAssignment
        {
            Subject = new Subject { Name = "Дерекқорлар", Credits = 5 },
            Group = new StudyGroup { Name = "ИСК243" },
            Teacher = new Teacher { FirstName = "Ерлан", LastName = "Сәрсенов" },
            AcademicYear = "2026-2027", Semester = 1
        };
        var rows = new[]
        {
            new GradeSheetRow("Әлібек Нұрлан", 90, 95, 88, GradeCalculator.Calculate(90, 95, 88)),
            new GradeSheetRow("Қасымов Арман", 40, 45, null, GradeCalculator.Calculate(40, 45, null)),
        };
        var pdf = PdfService.GradeSheet(a, rows);
        Assert.True(pdf.Length > 1000);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(pdf, 0, 4));
    }
}

/// <summary>Жадта іске қосылатын ең қарапайым SMTP сервер — SmtpEmailSender нақты SMTP протоколымен жұмыс істейтінін тексереді.</summary>
internal sealed class FakeSmtpServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _loop;
    public List<(List<string> Rcpt, string Data)> Messages { get; } = new();
    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public FakeSmtpServer()
    {
        _listener.Start();
        _loop = Task.Run(AcceptLoop);
    }

    private async Task AcceptLoop()
    {
        while (!_cts.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_cts.Token); }
            catch (OperationCanceledException) { return; }
            _ = Task.Run(() => Handle(client));
        }
    }

    private async Task Handle(TcpClient client)
    {
        using var _ = client;
        var stream = client.GetStream();
        var reader = new StreamReader(stream, Encoding.ASCII);
        var writer = new StreamWriter(stream, Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 fake.smtp ready");
        var rcpt = new List<string>();
        while (await reader.ReadLineAsync() is { } line)
        {
            var cmd = line.ToUpperInvariant();
            if (cmd.StartsWith("EHLO") || cmd.StartsWith("HELO")) await writer.WriteLineAsync("250 fake.smtp");
            else if (cmd.StartsWith("MAIL FROM")) { rcpt = new(); await writer.WriteLineAsync("250 OK"); }
            else if (cmd.StartsWith("RCPT TO")) { rcpt.Add(line[8..].Trim().Trim('<', '>', ':', ' ')); await writer.WriteLineAsync("250 OK"); }
            else if (cmd == "DATA")
            {
                await writer.WriteLineAsync("354 End data with <CR><LF>.<CR><LF>");
                var data = new StringBuilder();
                while (await reader.ReadLineAsync() is { } d && d != ".") data.AppendLine(d);
                lock (Messages) Messages.Add((rcpt, data.ToString()));
                await writer.WriteLineAsync("250 Queued");
            }
            else if (cmd == "QUIT") { await writer.WriteLineAsync("221 Bye"); return; }
            else await writer.WriteLineAsync("250 OK");
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        _listener.Stop();
        try { await _loop; } catch { /* тоқтатылды */ }
    }
}

public class SmtpSenderTests
{
    private static SmtpEmailSender Sender(int port) => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
    {
        ["Email:Smtp:Host"] = "127.0.0.1", ["Email:Smtp:Port"] = port.ToString(),
        ["Email:Smtp:EnableSsl"] = "false", ["Email:Smtp:From"] = "noreply@uni.kz"
    }).Build(), NullLogger<SmtpEmailSender>.Instance);

    [Fact]
    public async Task Sends_single_message_over_smtp()
    {
        await using var server = new FakeSmtpServer();
        await Sender(server.Port).SendAsync("student@uni.kz", "Test subject", "<p>Сәлем</p>");
        var m = Assert.Single(server.Messages);
        Assert.Contains("student@uni.kz", m.Rcpt);
        Assert.Contains("Subject: Test subject", m.Data);
    }

    [Fact]
    public async Task Bulk_message_is_split_into_bcc_batches()
    {
        await using var server = new FakeSmtpServer();
        var recipients = Enumerable.Range(1, 60).Select(i => $"s{i}@uni.kz").ToList();
        await Sender(server.Port).SendBulkAsync(recipients, "Хабарландыру", "<p>Ертең сабақ жоқ</p>");
        Assert.Equal(2, server.Messages.Count); // 50 + 10
        var all = server.Messages.SelectMany(m => m.Rcpt).ToHashSet();
        Assert.True(recipients.All(all.Contains));
        Assert.DoesNotContain("Bcc:", server.Messages[0].Data); // жасырын көшірме тақырыпта көрінбейді
    }
}
