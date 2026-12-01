using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;

var builder = WebApplication.CreateBuilder(args);

// Жергілікті құпия баптаулар (Admin email/құпиясөз). Файл .gitignore-да — репозиторийге түспейді.
// Production-да орнына environment variables қолданылады: SeedAdmin__Email, SeedAdmin__Password, ConnectionStrings__DefaultConnection
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: false);

// 1. Дерекқор провайдері (SQLite)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection")));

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

// 3. 6-апта: аватар сақтау қызметі
builder.Services.AddScoped<IAvatarStorage, AvatarStorage>();

builder.Services.AddControllersWithViews();

var app = builder.Build();

// 4. Миграция: тек конфигурацияда рұқсат етілсе (Development-та true, Production-да false).
//    Production-да миграция жариялау қадамында, резервтік көшірмеден кейін бір рет қолданылады (README).
await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

// 5. 7-апта: орта бойынша қате өңдеу
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();          // толық Stack Trace тек әзірлеушіге
}
else
{
    app.UseExceptionHandler("/Home/Error");   // пайдаланушыға қысқа хабарлама
    app.UseHsts();
}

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
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
