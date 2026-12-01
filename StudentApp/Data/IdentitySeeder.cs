using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentApp.Models;

namespace StudentApp.Data;

public static class IdentitySeeder
{
    public const string AdminRole = "Admin";
    public const string StudentRole = "Student";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        var db = sp.GetRequiredService<AppDbContext>();

        // Миграция әр іске қосылғанда емес — тек Database:ApplyMigrationsOnStartup = true болса
        if (config.GetValue<bool>("Database:ApplyMigrationsOnStartup"))
        {
            logger.LogInformation("Миграциялар қолданылуда...");
            await db.Database.MigrateAsync();
        }

        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            logger.LogCritical("Дерекқорда қолданылмаған миграциялар бар: {Migrations}. " +
                               "Алдымен 'dotnet ef database update' орындаңыз (README).", string.Join(", ", pending));
            return;
        }

        // 1. Рөлдер: тек жоқ болса ғана құрылады (бір рет)
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { AdminRole, StudentRole })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
                logger.LogInformation("Рөл құрылды: {Role}", role);
            }
        }

        // 2. Admin пайдаланушысы — деректер кодта ЕМЕС, User Secrets / env айнымалыларынан алынады
        var adminEmail = config["SeedAdmin:Email"];
        var adminPassword = config["SeedAdmin:Password"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning("SeedAdmin:Email/Password бапталмаған — Admin пайдаланушысы құрылмады. README қараңыз.");
            return;
        }

        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FirstName = "System",
                LastName = "Admin"
            };
            var result = await userManager.CreateAsync(admin, adminPassword);
            if (!result.Succeeded)
            {
                logger.LogError("Admin құрылмады: {Errors}",
                    string.Join("; ", result.Errors.Select(e => e.Description)));
                return;
            }
        }

        if (!await userManager.IsInRoleAsync(admin, AdminRole))
            await userManager.AddToRoleAsync(admin, AdminRole);
    }
}
