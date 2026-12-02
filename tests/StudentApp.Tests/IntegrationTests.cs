using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using StudentApp.Data;

namespace StudentApp.Tests;

/// <summary>
/// Нақты қолданбаны жадта іске қосады (уақытша SQLite файлы, миграциялар, демо деректер).
/// Тест деректері пайдаланушының дерекқорына тимейді.
/// </summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.local";
    public const string Password = "Test1234Pass";
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"studentapp-test-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
            ["Database:Provider"] = "Sqlite",
            ["Database:ApplyMigrationsOnStartup"] = "true",
            ["Database:SeedDemoData"] = "true",
            ["SeedAdmin:Email"] = AdminEmail,
            ["SeedAdmin:Password"] = Password,
            ["SeedDemo:TeacherPassword"] = Password,
            ["SeedDemo:StudentPassword"] = Password,
            ["Https:Redirect"] = "false",
            ["RateLimiting:AuthPermitLimit"] = "1000",
            ["Email:Smtp:Host"] = "",
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { _dbPath, _dbPath + "-wal", _dbPath + "-shm" })
            try { File.Delete(f); } catch (IOException) { }
    }
}

public class IntegrationTests : IClassFixture<AppFactory>
{
    private readonly AppFactory _factory;
    public IntegrationTests(AppFactory factory) => _factory = factory;

    private HttpClient NewClient() => _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static async Task<string> TokenFromAsync(HttpClient c, string path)
    {
        var html = await c.GetStringAsync(path);
        return Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
    }

    private async Task<HttpClient> LoginAsync(string email)
    {
        var c = NewClient();
        var token = await TokenFromAsync(c, "/Account/Login");
        var res = await c.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Email"] = email, ["Password"] = AppFactory.Password, ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        return c;
    }

    private async Task<string> ApiTokenAsync(string email)
    {
        var res = await NewClient().PostAsJsonAsync("/api/v1/auth/token", new { email, password = AppFactory.Password });
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()!;
    }

    [Fact]
    public async Task Seed_and_migrations_create_structure()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(6, db.Groups.Count());
        Assert.True(db.Students.Count() >= 12);
        Assert.True(db.Teachers.Any());
        Assert.True(db.Grades.Any());
    }

    [Fact]
    public async Task Anonymous_user_is_redirected_to_login()
    {
        var res = await NewClient().GetAsync("/Students");
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
        Assert.Contains("/Account/Login", res.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Admin_pages_render()
    {
        var c = await LoginAsync(AppFactory.AdminEmail);
        foreach (var path in new[] { "/Dashboard", "/Students", "/Groups", "/Teachers", "/Assignments", "/Schedule", "/Audit", "/Gradebook" })
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Student_cannot_open_gradebook_or_admin_pages()
    {
        var c = await LoginAsync("student@studentapp.kz");
        foreach (var path in new[] { "/Gradebook", "/Faculties", "/Students/Create", "/Audit" })
        {
            var res = await c.GetAsync(path);
            Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);
            Assert.Contains("AccessDenied", res.Headers.Location!.ToString());
        }
    }

    [Fact]
    public async Task Teacher_cannot_edit_another_teachers_gradebook()
    {
        int foreignId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            foreignId = db.TeachingAssignments.First(a => a.Teacher!.Email != "teacher@studentapp.kz").Id;
        }
        var c = await LoginAsync("teacher@studentapp.kz");
        var res = await c.GetAsync($"/Gradebook/Edit/{foreignId}");
        Assert.True(res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect);
    }

    [Fact]
    public async Task Api_token_flow_and_role_checks()
    {
        var api = NewClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.GetAsync("/api/v1/me")).StatusCode);

        api.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await ApiTokenAsync(AppFactory.AdminEmail));
        var page = await api.GetFromJsonAsync<JsonElement>("/api/v1/students?pageSize=5");
        Assert.True(page.GetProperty("total").GetInt32() >= 12);
        Assert.Equal(5, page.GetProperty("items").GetArrayLength());

        var student = NewClient();
        student.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await ApiTokenAsync("student@studentapp.kz"));
        Assert.Equal(HttpStatusCode.Forbidden, (await student.GetAsync("/api/v1/students")).StatusCode);
        var grades = await student.GetFromJsonAsync<JsonElement>("/api/v1/me/grades");
        Assert.True(grades.GetProperty("items").GetArrayLength() > 0);
        Assert.Equal(HttpStatusCode.OK, (await student.GetAsync("/api/v1/me/schedule")).StatusCode);
    }

    [Fact]
    public async Task Api_rejects_wrong_password_and_supports_refresh()
    {
        var bad = await NewClient().PostAsJsonAsync("/api/v1/auth/token", new { email = AppFactory.AdminEmail, password = "wrong" });
        Assert.Equal(HttpStatusCode.Unauthorized, bad.StatusCode);

        var res = await NewClient().PostAsJsonAsync("/api/v1/auth/token", new { email = AppFactory.AdminEmail, password = AppFactory.Password });
        var refresh = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("refreshToken").GetString();
        var refreshed = await NewClient().PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = refresh });
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        Assert.False(string.IsNullOrEmpty((await refreshed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("accessToken").GetString()));
    }

    [Fact]
    public async Task Grade_change_is_written_to_audit_log()
    {
        int assignmentId, studentId;
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var a = db.TeachingAssignments.First(x => x.Teacher!.Email == "teacher@studentapp.kz");
            assignmentId = a.Id;
            studentId = db.Students.First(s => s.GroupId == a.GroupId && !s.IsArchived).Id;
        }
        var c = await LoginAsync("teacher@studentapp.kz");
        var html = await c.GetStringAsync($"/Gradebook/Edit/{assignmentId}");
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var res = await c.PostAsync($"/Gradebook/Edit/{assignmentId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["rows[0].StudentId"] = studentId.ToString(), ["rows[0].Rk1"] = "77", ["rows[0].Rk2"] = "66", ["rows[0].Exam"] = "55",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, res.StatusCode);

        using var scope2 = _factory.Services.CreateScope();
        var db2 = scope2.ServiceProvider.GetRequiredService<AppDbContext>();
        var g = db2.Grades.Single(x => x.TeachingAssignmentId == assignmentId && x.StudentId == studentId);
        Assert.Equal(77, g.Rk1);
        Assert.Contains(db2.AuditLogs, l => l.EntityType == "Grade" && l.EntityId == g.Id.ToString() && l.UserName == "teacher@studentapp.kz");
    }

    [Fact]
    public async Task Post_without_antiforgery_token_is_rejected()
    {
        var c = await LoginAsync(AppFactory.AdminEmail);
        var res = await c.PostAsync("/Faculties/Create", new FormUrlEncodedContent(new Dictionary<string, string> { ["Name"] = "Hack" }));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
