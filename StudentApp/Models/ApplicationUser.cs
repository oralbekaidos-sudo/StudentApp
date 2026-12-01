using Microsoft.AspNetCore.Identity;

namespace StudentApp.Models;

// IdentityUser класынан мұраланған пайдаланушы: Email, PasswordHash т.б. дайын өрістер + өз өрістеріміз
public class ApplicationUser : IdentityUser
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
}
