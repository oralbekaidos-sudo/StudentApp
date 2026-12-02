using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentApp.Controllers;
using StudentApp.Data;
using StudentApp.Models;

namespace StudentApp.Services;

/// <summary>
/// Admin оқытушыға/студентке аккаунт ашады: құпиясөзсіз пайдаланушы құрылады, рөл беріледі,
/// email-ге "құпиясөз орнату" сілтемесі жіберіледі. Сілтеме арқылы құпиясөз орнатылғанда email расталады.
/// </summary>
public class AccountInviter
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly IAppEmailSender _email;
    private readonly ILogger<AccountInviter> _logger;
    private readonly Microsoft.Extensions.Localization.IStringLocalizer<SharedResource> _t;

    public AccountInviter(UserManager<ApplicationUser> users, IAppEmailSender email, ILogger<AccountInviter> logger,
        Microsoft.Extensions.Localization.IStringLocalizer<SharedResource> t)
    {
        _users = users;
        _email = email;
        _logger = logger;
        _t = t;
    }

    /// <returns>(пайдаланушы, қате хабарлама). Қате болса пайдаланушы null.</returns>
    public async Task<(ApplicationUser? User, string? Error)> InviteAsync(string email, string firstName, string lastName,
        string role, IUrlHelper url, string scheme)
    {
        var user = await _users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, FirstName = firstName, LastName = lastName };
            var created = await _users.CreateAsync(user); // құпиясөзсіз — пайдаланушы өзі орнатады
            if (!created.Succeeded)
                return (null, string.Join("; ", created.Errors.Select(e => e.Description)));
        }

        if (!await _users.IsInRoleAsync(user, role))
            await _users.AddToRoleAsync(user, role);
        if (role == IdentitySeeder.TeacherRole && await _users.IsInRoleAsync(user, IdentitySeeder.StudentRole))
            await _users.RemoveFromRoleAsync(user, IdentitySeeder.StudentRole);

        await AccountController.SendPasswordResetEmailAsync(_users, _email, _t, url, scheme, user, invitation: true);
        _logger.LogInformation("Шақыру жіберілді: {Email} ({Role})", email, role);
        return (user, null);
    }
}
