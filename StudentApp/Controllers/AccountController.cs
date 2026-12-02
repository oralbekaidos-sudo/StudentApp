using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using StudentApp.Data;
using StudentApp.Models;
using StudentApp.Services;
using StudentApp.ViewModels;

namespace StudentApp.Controllers;

public class AccountController : LocalizedController
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IAppEmailSender _email;
    private readonly AccountLinker _linker;
    private readonly ILogger<AccountController> _logger;

    public AccountController(UserManager<ApplicationUser> userManager,
                             SignInManager<ApplicationUser> signInManager,
                             IAppEmailSender email,
                             AccountLinker linker,
                             ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _email = email;
        _linker = linker;
        _logger = logger;
    }

    // ---------- ТІРКЕЛУ ----------
    [HttpGet, AllowAnonymous]
    public IActionResult Register() => View();

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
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
                    ? T["Бұл email бұрын тіркелген."].Value
                    : error.Description;
                if (shown.Add(message))
                    ModelState.AddModelError(string.Empty, message);
            }
            return View(model);
        }

        // Жаңа пайдаланушыға әдепкі Student рөлі.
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
            ModelState.AddModelError(string.Empty, T["Тіркелу кезінде сервер қатесі. Кейінірек қайталап көріңіз."].Value);
            return View(model);
        }
        _logger.LogInformation("Жаңа пайдаланушы тіркелді: {Email} (Student)", user.Email);

        await SendConfirmationEmailAsync(user);

        if (_userManager.Options.SignIn.RequireConfirmedEmail)
        {
            TempData["Message"] = T["Тіркелу сәтті өтті! Email-ге жіберілген сілтеме арқылы поштаңызды растаңыз."].Value;
            return RedirectToAction(nameof(Login));
        }

        await _signInManager.SignInAsync(user, isPersistent: false);
        TempData["Message"] = T["Тіркелу сәтті өтті! Сіздің рөліңіз: Student. Email-ді растасаңыз, аккаунтыңыз студент жазбасына байланысады."].Value;
        return RedirectToAction("Index", "Students");
    }

    // ---------- EMAIL РАСТАУ ----------
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? code)
    {
        if (userId is null || code is null) return RedirectToAction("Index", "Home");
        var user = await _userManager.FindByIdAsync(userId);
        if (user is null) return View("ConfirmEmail", false);

        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code)); }
        catch (FormatException) { return View("ConfirmEmail", false); }

        var result = await _userManager.ConfirmEmailAsync(user, token);
        if (!result.Succeeded) return View("ConfirmEmail", false);

        await _linker.LinkAsync(user); // email расталды — енді студент/оқытушы жазбасына байланыстыруға болады
        if (_signInManager.IsSignedIn(User) && _userManager.GetUserId(User) == user.Id)
            await _signInManager.RefreshSignInAsync(user); // жаңа рөлдер cookie-ге түседі

        _logger.LogInformation("Email расталды: {Email}", user.Email);
        return View("ConfirmEmail", true);
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> ResendConfirmation()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null) return Challenge();
        if (!user.EmailConfirmed) await SendConfirmationEmailAsync(user);
        TempData["Message"] = T["Растау хаты қайта жіберілді."].Value;
        return RedirectToAction("Index", "Manage");
    }

    // ---------- КІРУ ----------
    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
        => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var result = await _signInManager.PasswordSignInAsync(
            model.Email, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation("Пайдаланушы кірді: {Email}", model.Email);
            return RedirectToLocal(model.ReturnUrl);
        }

        if (result.RequiresTwoFactor)
            return RedirectToAction(nameof(LoginWith2fa), new { returnUrl = model.ReturnUrl, rememberMe = model.RememberMe });

        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, T["Аккаунт уақытша бұғатталды. Кейінірек көріңіз."].Value);
        else if (result.IsNotAllowed)
            ModelState.AddModelError(string.Empty, T["Кіру үшін алдымен email-ді растаңыз."].Value);
        else
            ModelState.AddModelError(string.Empty, T["Email немесе құпиясөз қате."].Value);

        return View(model);
    }

    // ---------- ЕКІ ФАКТОРЛЫ КІРУ (2FA) ----------
    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> LoginWith2fa(bool rememberMe, string? returnUrl = null)
    {
        // Құпиясөз дұрыс енгізілген болуы керек (TwoFactorUserId cookie)
        if (await _signInManager.GetTwoFactorAuthenticationUserAsync() is null)
            return RedirectToAction(nameof(Login));
        return View(new LoginWith2faViewModel { RememberMe = rememberMe, ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> LoginWith2fa(LoginWith2faViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (await _signInManager.GetTwoFactorAuthenticationUserAsync() is null)
            return RedirectToAction(nameof(Login));

        var code = model.Code.Replace(" ", string.Empty).Replace("-", string.Empty);
        var result = await _signInManager.TwoFactorAuthenticatorSignInAsync(code, model.RememberMe, model.RememberMachine);
        if (result.Succeeded) return RedirectToLocal(model.ReturnUrl);
        if (result.IsLockedOut)
            ModelState.AddModelError(string.Empty, T["Аккаунт уақытша бұғатталды."].Value);
        else
            ModelState.AddModelError(nameof(model.Code), T["Код қате."].Value);
        return View(model);
    }

    [HttpGet, AllowAnonymous]
    public async Task<IActionResult> LoginWithRecoveryCode(string? returnUrl = null)
    {
        if (await _signInManager.GetTwoFactorAuthenticationUserAsync() is null)
            return RedirectToAction(nameof(Login));
        return View(new LoginWithRecoveryCodeViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> LoginWithRecoveryCode(LoginWithRecoveryCodeViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        if (await _signInManager.GetTwoFactorAuthenticationUserAsync() is null)
            return RedirectToAction(nameof(Login));

        var result = await _signInManager.TwoFactorRecoveryCodeSignInAsync(model.RecoveryCode.Replace(" ", string.Empty));
        if (result.Succeeded) return RedirectToLocal(model.ReturnUrl);
        ModelState.AddModelError(nameof(model.RecoveryCode), result.IsLockedOut ? T["Аккаунт уақытша бұғатталды."].Value : T["Қалпына келтіру коды қате."].Value);
        return View(model);
    }

    // ---------- ҚҰПИЯСӨЗДІ ҚАЛПЫНА КЕЛТІРУ ----------
    [HttpGet, AllowAnonymous]
    public IActionResult ForgotPassword() => View();

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user is not null)
            await SendPasswordResetEmailAsync(user, invitation: false);

        // Email бар-жоғын ашпау үшін (user enumeration) жауап әрқашан бірдей
        return View("ForgotPasswordConfirmation");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult ResetPassword(string? code, string? email)
    {
        if (code is null) return BadRequest();
        return View(new ResetPasswordViewModel { Code = code, Email = email ?? string.Empty });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("auth")]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user is null)
            return View("ResetPasswordConfirmation"); // email бар-жоғын ашпаймыз

        string token;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(model.Code)); }
        catch (FormatException) { ModelState.AddModelError(string.Empty, T["Сілтеме жарамсыз."].Value); return View(model); }

        var result = await _userManager.ResetPasswordAsync(user, token, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(string.Empty, e.Code == "InvalidToken" ? T["Сілтеме жарамсыз немесе мерзімі өтіп кеткен."].Value : e.Description);
            return View(model);
        }

        // Хат email-ге жеткен — демек, пошта иесі расталды (шақыру арқылы келген оқытушы/студент үшін маңызды)
        if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);
            await _linker.LinkAsync(user);
        }
        await _userManager.ResetAccessFailedCountAsync(user);
        _logger.LogInformation("Құпиясөз жаңартылды: {Email}", user.Email);
        return View("ResetPasswordConfirmation");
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

    // ---------- Көмекші әдістер ----------
    private IActionResult RedirectToLocal(string? returnUrl)
    {
        // Open redirect шабуылынан қорғау: тек жергілікті URL
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "Dashboard");
    }

    private async Task SendConfirmationEmailAsync(ApplicationUser user)
    {
        var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = Url.Action(nameof(ConfirmEmail), "Account", new { userId = user.Id, code }, Request.Scheme)!;
        // Хат ағымдағы тілде жіберіледі; аргументтер HTML-кодталады, ал аударма мәтіндегі тегтер — бізге тиесілі
        var t = T;
        await _email.SendAsync(user.Email!, t["StudentApp: email-ді растаңыз"].Value,
            t["<p>Сәлеметсіз бе, {0}!</p><p>Email-ді растау үшін сілтемені басыңыз: <a href=\"{1}\">растау</a></p><p>Егер сіз тіркелмеген болсаңыз, бұл хатты елемеңіз.</p>",
              HtmlEncoder.Default.Encode(user.FirstName), HtmlEncoder.Default.Encode(link)].Value);
    }

    /// <summary>Құпиясөзді қалпына келтіру немесе Admin шақыруы (жаңа аккаунтқа құпиясөз орнату).</summary>
    internal async Task SendPasswordResetEmailAsync(ApplicationUser user, bool invitation)
        => await SendPasswordResetEmailAsync(_userManager, _email, T, Url, Request.Scheme, user, invitation);

    internal static async Task SendPasswordResetEmailAsync(UserManager<ApplicationUser> users, IAppEmailSender email,
        Microsoft.Extensions.Localization.IStringLocalizer t, IUrlHelper url, string scheme, ApplicationUser user, bool invitation)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        var code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        var link = url.Action(nameof(ResetPassword), "Account", new { code, email = user.Email }, scheme)!;
        var safeLink = HtmlEncoder.Default.Encode(link);
        var name = HtmlEncoder.Default.Encode(user.FirstName);
        if (invitation)
            await email.SendAsync(user.Email!, t["StudentApp: жүйеге шақыру"].Value,
                t["<p>Сәлеметсіз бе, {0}!</p><p>Сізге StudentApp жүйесінде аккаунт ашылды. Құпиясөз орнату үшін: <a href=\"{1}\">құпиясөз орнату</a></p>",
                  name, safeLink].Value);
        else
            await email.SendAsync(user.Email!, t["StudentApp: құпиясөзді қалпына келтіру"].Value,
                t["<p>Құпиясөзді жаңарту үшін: <a href=\"{0}\">жаңа құпиясөз орнату</a></p><p>Егер сіз сұрамаған болсаңыз, бұл хатты елемеңіз.</p>",
                  safeLink].Value);
    }
}
