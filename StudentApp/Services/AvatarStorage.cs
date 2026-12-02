namespace StudentApp.Services;

public interface IAvatarStorage
{
    /// <summary>Файлды тексереді. Қате болса — пайдаланушыға түсінікті хабарлама, болмаса null.</summary>
    Task<string?> ValidateAsync(IFormFile file);

    /// <summary>Файлды Guid атауымен сақтап, салыстырмалы жолын қайтарады (/uploads/avatars/...).</summary>
    Task<string> SaveAsync(IFormFile file);

    void Delete(string? relativePath);
}

public class AvatarStorage : IAvatarStorage
{
    public const long MaxBytes = 2 * 1024 * 1024; // 2 МБ
    private const string RelativeFolder = "uploads/avatars";

    // Рұқсат етілген кеңейтім -> MIME түрі
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
    };

    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AvatarStorage> _logger;
    private readonly Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? _t;

    public AvatarStorage(IWebHostEnvironment env, ILogger<AvatarStorage> logger, Microsoft.Extensions.Localization.IStringLocalizer<SharedResource>? t = null)
    {
        _env = env;
        _logger = logger;
        _t = t;
    }

    // Аударма: localizer болмаса (unit-тест), қазақша мәтін форматталып қайтарылады
    private string Tr(string key, params object[] args)
        => _t is null ? string.Format(key, args) : _t[key, args].Value;


    public async Task<string?> ValidateAsync(IFormFile file)
    {
        if (file.Length == 0)
            return Tr("Файл бос.");

        if (file.Length > MaxBytes)
            return Tr("Файл өлшемі 2 МБ-тан аспауы керек (жіберілгені: {0:0.0} МБ).", file.Length / 1024.0 / 1024.0);

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrEmpty(ext) || !Allowed.TryGetValue(ext, out var expectedMime))
            return Tr("Тек .jpg, .jpeg және .png суреттеріне рұқсат етіледі.");

        if (!IsAcceptedContentType(file.ContentType, expectedMime))
            return Tr("Файлдың мазмұн түрі (Content-Type) кеңейтіміне сәйкес емес.");

        // Кеңейтім мен Content-Type клиенттен келеді, сондықтан файлдың алғашқы байттарын (сигнатурасын) тексереміз
        if (!await HasImageSignatureAsync(file, expectedMime))
        {
            _logger.LogWarning("Сурет сигнатурасы сәйкес емес: {FileName}", file.FileName);
            return Tr("Файл нақты JPEG немесе PNG суреті емес.");
        }

        return null;
    }

    public async Task<string> SaveAsync(IFormFile file)
    {
        var folder = Path.Combine(_env.WebRootPath, RelativeFolder);
        Directory.CreateDirectory(folder); // бума жоқ болса құрылады

        var ext = Allowed[Path.GetExtension(file.FileName)] == "image/png" ? ".png" : ".jpg";
        var fileName = $"{Guid.NewGuid():N}{ext}"; // клиенттің файл атауы қолданылмайды
        var fullPath = Path.Combine(folder, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.CreateNew))
        {
            await file.CopyToAsync(stream);
        }

        _logger.LogInformation("Аватар сақталды: {FileName} ({Bytes} байт)", fileName, file.Length);
        return $"/{RelativeFolder}/{fileName}";
    }

    public void Delete(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || !relativePath.StartsWith($"/{RelativeFolder}/"))
            return;

        var fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, relativePath.TrimStart('/')));
        var root = Path.GetFullPath(Path.Combine(_env.WebRootPath, RelativeFolder));
        if (fullPath.StartsWith(root) && File.Exists(fullPath))
            File.Delete(fullPath);
    }

    // Кейбір браузерлер/клиенттер JPEG үшін стандарттан тыс "image/jpg" не "image/pjpeg" жібереді.
    // Нақты қорғаныс — сигнатура тексерісі, сондықтан бұл балама атауларды қабылдау қауіпсіз.
    private static bool IsAcceptedContentType(string? contentType, string expectedMime)
    {
        var ct = (contentType ?? string.Empty).Split(';')[0].Trim();
        if (string.Equals(ct, expectedMime, StringComparison.OrdinalIgnoreCase))
            return true;
        return expectedMime == "image/jpeg" &&
               (ct.Equals("image/jpg", StringComparison.OrdinalIgnoreCase) ||
                ct.Equals("image/pjpeg", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<bool> HasImageSignatureAsync(IFormFile file, string mime)
    {
        var header = new byte[8];
        await using var s = file.OpenReadStream();
        var read = await s.ReadAsync(header.AsMemory(0, header.Length));
        if (mime == "image/png")
            return read >= 8 && header.AsSpan(0, 8).SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        return read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;
    }
}
