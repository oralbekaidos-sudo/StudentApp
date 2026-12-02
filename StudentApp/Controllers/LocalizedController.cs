using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace StudentApp.Controllers;

/// <summary>
/// Контроллерлерге ортақ аудармашы: T["қазақша мәтін"] ағымдағы тілге (kk/ru/en) аударады.
/// Кілт — қазақша мәтін, аудармалары Resources/SharedResource.*.resx файлдарында.
/// </summary>
public abstract class LocalizedController : Controller
{
    private IStringLocalizer<SharedResource>? _t;
    protected IStringLocalizer<SharedResource> T =>
        _t ??= HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
}

public abstract class LocalizedApiController : ControllerBase
{
    private IStringLocalizer<SharedResource>? _t;
    protected IStringLocalizer<SharedResource> T =>
        _t ??= HttpContext.RequestServices.GetRequiredService<IStringLocalizer<SharedResource>>();
}
