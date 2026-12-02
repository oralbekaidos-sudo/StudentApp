using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using StudentApp.Data;

namespace StudentApp.Controllers;

public class HomeController : LocalizedController
{
    private static readonly HashSet<string> Cultures = new() { "kk-KZ", "ru-RU", "en-US" };
    private readonly ILogger<HomeController> _logger;

    public HomeController(ILogger<HomeController> logger) => _logger = logger;

    // Кірген пайдаланушы бірден өз басты бетіне (Dashboard) өтеді
    public IActionResult Index()
        => User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Dashboard") : View();

    // Тіл ауыстыру: таңдау бір жылға cookie-де сақталады
    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string culture, string? returnUrl)
    {
        if (Cultures.Contains(culture))
        {
            Response.Cookies.Append(CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, HttpOnly = true, SameSite = SameSiteMode.Lax });
        }
        return LocalRedirect(!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? returnUrl : "/");
    }

    // Production: пайдаланушыға қысқа хабарлама, толық мәлімет — журналға
    [AllowAnonymous]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        var feature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        var requestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        if (feature?.Error is not null)
            _logger.LogError(feature.Error, "Өңделмеген қате. Path={Path} RequestId={RequestId}", feature.Path, requestId);

        ViewData["RequestId"] = requestId;
        return View();
    }

    // 7-апта T09: Production режимінде қатені әдейі туғызу (тек Admin).
    // Әдепкі бойынша өшірулі: тек Diagnostics:EnableThrowTest = true болса жұмыс істейді
    // (launchSettings-тағы "StudentApp (Production)" профилінде қосылған), нақты серверде 404.
    [Authorize(Roles = IdentitySeeder.AdminRole)]
    public IActionResult ThrowTest([FromServices] IConfiguration config)
    {
        if (!config.GetValue<bool>("Diagnostics:EnableThrowTest"))
            return NotFound();
        throw new InvalidOperationException("T09 тесті үшін әдейі туғызылған қате.");
    }
}
