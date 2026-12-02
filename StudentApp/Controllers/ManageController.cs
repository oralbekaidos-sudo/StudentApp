using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using QRCoder;
using StudentApp.Models;
using StudentApp.ViewModels;

namespace StudentApp.Controllers;

/// <summary>Жеке баптаулар: құпиясөзді өзгерту, email растау, екі факторлы аутентификация (TOTP).</summary>
[Authorize]
public class ManageController : LocalizedController
{
    private const string AuthenticatorUriFormat = "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6";

    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly ILogger<ManageController> _logger;

    public ManageController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, ILogger<ManageController> logger)
    {
        _users = users;
        _signIn = signIn;
        _logger = logger;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        ViewBag.TwoFactorEnabled = await _users.GetTwoFactorEnabledAsync(user);
        ViewBag.RecoveryCodesLeft = await _users.CountRecoveryCodesAsync(user);
        ViewBag.Roles = await _users.GetRolesAsync(user);
        return View(user);
    }

    // ---------- ҚҰПИЯСӨЗ ----------
    [HttpGet]
    public IActionResult ChangePassword() => View();

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();

        var result = await _users.ChangePasswordAsync(user, model.OldPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors)
                ModelState.AddModelError(string.Empty, e.Code == "PasswordMismatch" ? T["Қазіргі құпиясөз қате."].Value : e.Description);
            return View(model);
        }
        await _signIn.RefreshSignInAsync(user);
        _logger.LogInformation("Құпиясөз өзгертілді: {Email}", user.Email);
        TempData["Message"] = T["Құпиясөз өзгертілді."].Value;
        return RedirectToAction(nameof(Index));
    }

    // ---------- 2FA ----------
    [HttpGet]
    public async Task<IActionResult> EnableAuthenticator()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        return View(await BuildAuthenticatorModelAsync(user));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EnableAuthenticator(EnableAuthenticatorViewModel model)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();

        if (!ModelState.IsValid)
            return View(await BuildAuthenticatorModelAsync(user));

        var code = model.Code.Replace(" ", string.Empty).Replace("-", string.Empty);
        var valid = await _users.VerifyTwoFactorTokenAsync(user, _users.Options.Tokens.AuthenticatorTokenProvider, code);
        if (!valid)
        {
            ModelState.AddModelError(nameof(model.Code), T["Код қате. Телефондағы уақыттың дұрыстығын тексеріңіз."].Value);
            return View(await BuildAuthenticatorModelAsync(user));
        }

        await _users.SetTwoFactorEnabledAsync(user, true);
        _logger.LogInformation("2FA қосылды: {Email}", user.Email);
        var codes = await _users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        TempData["RecoveryCodes"] = string.Join(" ", codes!);
        return RedirectToAction(nameof(RecoveryCodes));
    }

    [HttpGet]
    public IActionResult RecoveryCodes()
    {
        // Кодтар тек бір рет — генерацияланған сәтте көрсетіледі
        if (TempData["RecoveryCodes"] is not string codes) return RedirectToAction(nameof(Index));
        return View(codes.Split(' '));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateRecoveryCodes()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        if (!await _users.GetTwoFactorEnabledAsync(user)) return RedirectToAction(nameof(Index));
        var codes = await _users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        TempData["RecoveryCodes"] = string.Join(" ", codes!);
        return RedirectToAction(nameof(RecoveryCodes));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Disable2fa()
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return Challenge();
        await _users.SetTwoFactorEnabledAsync(user, false);
        await _users.ResetAuthenticatorKeyAsync(user); // ескі QR қайта жарамсын
        await _signIn.RefreshSignInAsync(user);
        _logger.LogWarning("2FA өшірілді: {Email}", user.Email);
        TempData["Message"] = T["Екі факторлы аутентификация өшірілді."].Value;
        return RedirectToAction(nameof(Index));
    }

    private async Task<EnableAuthenticatorViewModel> BuildAuthenticatorModelAsync(ApplicationUser user)
    {
        var key = await _users.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await _users.ResetAuthenticatorKeyAsync(user);
            key = await _users.GetAuthenticatorKeyAsync(user);
        }

        var uri = string.Format(AuthenticatorUriFormat,
            UrlEncoder.Default.Encode("StudentApp"), UrlEncoder.Default.Encode(user.Email!), key);

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data).GetGraphic(6);

        return new EnableAuthenticatorViewModel
        {
            SharedKey = FormatKey(key!),
            AuthenticatorUri = uri,
            QrCodeDataUri = "data:image/png;base64," + Convert.ToBase64String(png)
        };
    }

    // Қолмен енгізуге ыңғайлы: 4 таңбадан топтап, кіші әріппен
    private static string FormatKey(string key)
        => string.Join(" ", Enumerable.Range(0, (key.Length + 3) / 4)
            .Select(i => key.Substring(i * 4, Math.Min(4, key.Length - i * 4)))).ToLowerInvariant();
}
