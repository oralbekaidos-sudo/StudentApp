using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;

var builder = WebApplication.CreateBuilder(args);

// Жергілікті құпия баптаулар (Admin email/құпиясөз). Файл .gitignore-да — репозиторийге түспейді.
// Production-да орнына environment variables қолданылады: SeedAdmin__Email, SeedAdmin__Password, ConnectionStrings__DefaultConnection
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);

// 1. Дерекқор: SQLite (әдепкі) немесе PostgreSQL (Database:Provider = PostgreSql)
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditInterceptor>();
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
if (provider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
{
    builder.Services.AddDbContext<AppDbContext, PostgresAppDbContext>((sp, options) => options
        .UseNpgsql(builder.Configuration.GetConnectionString("Postgres"))
        .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
}
else
{
    builder.Services.AddDbContext<AppDbContext>((sp, options) => options
        .UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection"))
        .AddInterceptors(sp.GetRequiredService<AuditInterceptor>()));
}

// 2. Identity қызметтері
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 8;
    options.Password.RequireDigit = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.User.RequireUniqueEmail = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    // true болса, email расталмайынша кіруге болмайды (Production-да қосуға болады)
    options.SignIn.RequireConfirmedEmail = builder.Configuration.GetValue<bool>("Identity:RequireConfirmedEmail");
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(2);
});

// REST API (мобильді қосымша үшін): Bearer токен. MVC беттері бұрынғыдай cookie қолданады.
builder.Services.AddAuthentication().AddBearerToken(IdentityConstants.BearerScheme, o =>
{
    o.BearerTokenExpiration = TimeSpan.FromHours(1);
    o.RefreshTokenExpiration = TimeSpan.FromDays(14);
});

// Кілттер бума/томда сақталса, қайта іске қосқанда (Docker) cookie мен токендер жарамды қалады
var keysPath = builder.Configuration["DataProtection:KeysPath"];
if (!string.IsNullOrWhiteSpace(keysPath))
    builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(keysPath)).SetApplicationName("StudentApp");

// 3. Қолданба сервистері
builder.Services.AddScoped<IAvatarStorage, AvatarStorage>();
builder.Services.AddScoped<Lookups>();
builder.Services.AddScoped<CurrentPerson>();
builder.Services.AddScoped<AccountLinker>();
builder.Services.AddScoped<AccountInviter>();
builder.Services.AddScoped<StudentImportService>();
builder.Services.AddScoped<ScheduleService>();
if (!string.IsNullOrWhiteSpace(builder.Configuration["Email:Smtp:Host"]))
    builder.Services.AddScoped<IAppEmailSender, SmtpEmailSender>();
else
    builder.Services.AddScoped<IAppEmailSender, FileEmailSender>();

// 4. Үш тіл: қазақша (әдепкі), орысша, ағылшынша. Таңдау cookie-де сақталады.
builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");
var cultures = new[] { "kk-KZ", "ru-RU", "en-US" }.Select(c => new CultureInfo(c)).ToList();
builder.Services.Configure<RequestLocalizationOptions>(o =>
{
    o.DefaultRequestCulture = new RequestCulture("kk-KZ");
    o.SupportedCultures = cultures;
    o.SupportedUICultures = cultures;
    o.RequestCultureProviders = new List<IRequestCultureProvider>
    {
        new QueryStringRequestCultureProvider(),
        new CookieRequestCultureProvider()
    };
});

// 5. Кіру әрекеттерін шектеу (brute force): бір IP-ден минутына 10 сұраныс
var authPermitLimit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = authPermitLimit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

// Модельдердегі [Display]/[Required] мәтіндері де SharedResource арқылы аударылады (кілт — қазақша мәтін)
builder.Services.AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(o => o.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(StudentApp.SharedResource)));
builder.Services.AddOpenApi();

var app = builder.Build();

// 6. Миграция: тек конфигурацияда рұқсат етілсе (Development-та true, Production-да false).
//    Production-да миграция жариялау қадамында, резервтік көшірмеден кейін бір рет қолданылады (README).
await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

// 7. Орта бойынша қате өңдеу
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();          // толық Stack Trace тек әзірлеушіге
}
else
{
    app.UseExceptionHandler("/Home/Error");   // пайдаланушыға қысқа хабарлама
    app.UseHsts();
}

if (app.Configuration.GetValue("Https:Redirect", true))
    app.UseHttpsRedirection();

// Жүктелген файлдар: браузер мазмұн түрін "болжамауы" үшін nosniff
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/uploads"))
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    await next();
});
app.UseStaticFiles();

app.UseRouting();
app.UseRequestLocalization();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment())
    app.MapOpenApi(); // /openapi/v1.json

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Integration тесттер (WebApplicationFactory<Program>) үшін
public partial class Program { }
