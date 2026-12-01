using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.ViewModels;

namespace StudentApp.Controllers;

public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ILogger<AccountController> _logger;

    public AccountController(UserManager<ApplicationUser> userManager,
                             SignInManager<ApplicationUser> signInManager,
                             ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _logger = logger;
    }

    // ---------- ТІРКЕЛУ ----------
    [HttpGet, AllowAnonymous]
    public IActionResult Register() => View();

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)          // серверлік валидация: бос/қате деректер өтпейді
            return View(model);

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim()
        };

        var result = await _userManager.CreateAsync(user, model.Password); // құпиясөз хэштеледі
        if (!result.Succeeded)
        {
            // UserName = Email болғандықтан Identity бір email үшін ЕКІ қате қайтарады
            // (DuplicateUserName + DuplicateEmail). Бірдей хабарлама қайталанбауы үшін HashSet қолданылады.
            var shown = new HashSet<string>();
            foreach (var error in result.Errors)
            {
                _logger.LogWarning("Тіркелу қатесі {Code}: {Description}", error.Code, error.Description);
                var message = error.Code is "DuplicateEmail" or "DuplicateUserName"
                    ? "Бұл email бұрын тіркелген."
                    : error.Description;
                if (shown.Add(message))
                    ModelState.AddModelError(string.Empty, message);
            }
            return View(model);
        }

        // Жаңа пайдаланушыға әдепкі Student рөлі
        // Рөл жоқ болса (мысалы, seeder миграция қолданылмағандықтан тоқтаса) ерекшелік шығады —
        // мұндай жағдайда рөлсіз пайдаланушы қалмауы үшін ол жойылады.
        IdentityResult roleResult;
        try
        {
            roleResult = await _userManager.AddToRoleAsync(user, IdentitySeeder.StudentRole);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Student рөлі табылмады");
            roleResult = IdentityResult.Failed(new IdentityError { Code = "RoleMissing", Description = ex.Message });
        }
        if (!roleResult.Succeeded)
        {
            _logger.LogError("Student рөлі берілмеді: {Errors}",
                string.Join("; ", roleResult.Errors.Select(e => e.Description)));
            await _userManager.DeleteAsync(user);
            ModelState.AddModelError(string.Empty, "Тіркелу кезінде сервер қатесі. Кейінірек қайталап көріңіз.");
            return View(model);
        }
        _logger.LogInformation("Жаңа пайдаланушы тіркелді: {Email} (Student)", user.Email);

        await _signInManager.SignInAsync(user, isPersistent: false);
        TempData["Message"] = "Тіркелу сәтті өтті! Сіздің рөліңіз: Student.";
        return RedirectToAction("Index", "Students");
    }

    // ---------- КІРУ ----------
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
        => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _signInManager.PasswordSignInAsync(
            model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation("Пайдаланушы кірді: {Email}", model.Email);
            // Open redirect шабуылынан қорғау: тек жергілікті URL
            if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return LocalRedirect(model.ReturnUrl);
            return RedirectToAction("Index", "Students");
        }

        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, "Аккаунт уақытша бұғатталды. Кейінірек көріңіз.");
        else
            ModelState.AddModelError(string.Empty, "Email немесе құпиясөз қате.");

        return View(model);
    }

    // ---------- ШЫҒУ (тек POST) ----------
    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        _logger.LogInformation("Пайдаланушы шықты.");
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
