using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StudentApp.Data;
using StudentApp.Models;

namespace StudentApp.Services;

/// <summary>
/// Аккаунтты Student/Teacher жазбасына байланыстырады. Тек email расталғаннан кейін шақырылады —
/// әйтпесе біреу басқаның email-ымен тіркеліп, оның бағаларын көре алар еді.
/// </summary>
public class AccountLinker
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ILogger<AccountLinker> _logger;

    public AccountLinker(AppDbContext db, UserManager<ApplicationUser> users, ILogger<AccountLinker> logger)
    {
        _db = db;
        _users = users;
        _logger = logger;
    }

    public async Task LinkAsync(ApplicationUser user)
    {
        if (!user.EmailConfirmed || string.IsNullOrEmpty(user.Email)) return;
        var email = user.Email.ToUpperInvariant();

        var teacher = await _db.Teachers.FirstOrDefaultAsync(t => t.UserId == null && t.Email.ToUpper() == email);
        if (teacher is not null)
        {
            teacher.UserId = user.Id;
            await _db.SaveChangesAsync();
            if (!await _users.IsInRoleAsync(user, IdentitySeeder.TeacherRole))
                await _users.AddToRoleAsync(user, IdentitySeeder.TeacherRole);
            if (await _users.IsInRoleAsync(user, IdentitySeeder.StudentRole))
                await _users.RemoveFromRoleAsync(user, IdentitySeeder.StudentRole);
            await _users.UpdateSecurityStampAsync(user); // рөл өзгерді — cookie қайта жасалады
            _logger.LogInformation("Аккаунт оқытушыға байланысты: {Email} → Teacher #{Id}", user.Email, teacher.Id);
            return;
        }

        var student = await _db.Students.FirstOrDefaultAsync(s => s.UserId == null && s.Email != null && s.Email.ToUpper() == email);
        if (student is not null)
        {
            student.UserId = user.Id;
            await _db.SaveChangesAsync();
            if (!await _users.IsInRoleAsync(user, IdentitySeeder.StudentRole))
                await _users.AddToRoleAsync(user, IdentitySeeder.StudentRole);
            _logger.LogInformation("Аккаунт студентке байланысты: {Email} → Student #{Id}", user.Email, student.Id);
        }
    }
}
