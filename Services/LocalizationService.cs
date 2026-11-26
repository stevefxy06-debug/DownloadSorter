using System.Globalization;
using System.Resources;

namespace DownloadSorter.Services;

public sealed record LanguageOption(string Code, string CultureName, string NativeName);

public static class LocalizationService
{
    private static readonly ResourceManager Manager =
        new("DownloadSorter.Resources.Strings", typeof(LocalizationService).Assembly);

    public static event EventHandler? LanguageChanged;

    public static IReadOnlyList<LanguageOption> Languages { get; } =
        LanguagesData.Items.Select(i => new LanguageOption(i.Code, i.Culture, i.NativeName)).ToList();

    public static string CurrentCode { get; private set; } = "en";

    public static string CurrentCultureName { get; private set; } = "en";

    public static bool IsRightToLeft
    {
        get
        {
            try { return CultureInfo.GetCultureInfo(CurrentCultureName).TextInfo.IsRightToLeft; }
            catch { return false; }
        }
    }

    public static void Initialize(string? savedCode) => Apply(savedCode ?? "auto");

    public static string Normalize(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "auto";
        string value = code.Trim();
        if (value.Equals("auto", StringComparison.OrdinalIgnoreCase)) return "auto";
        if (Languages.Any(l => l.Code.Equals(value, StringComparison.OrdinalIgnoreCase)))
            return Languages.First(l => l.Code.Equals(value, StringComparison.OrdinalIgnoreCase)).Code;

        string two = value.Split('-')[0].ToLowerInvariant();
        var byTwo = Languages.FirstOrDefault(l => l.Code.Equals(two, StringComparison.OrdinalIgnoreCase));
        return byTwo?.Code ?? "auto";
    }

    public static string DetectSystemCode()
    {
        var culture = CultureInfo.CurrentUICulture;
        string name = culture.Name;
        if (name.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
        {
            if (name.Contains("Hant") || name.EndsWith("TW") || name.EndsWith("HK") || name.EndsWith("MO"))
                return "zh-TW";
            return "zh-CN";
        }

        string legacy = name switch
        {
            "iw-IL" or "iw" => "he",
            "in-ID" or "in" => "id",
            "nb-NO" or "nn-NO" or "no-NO" or "no" => "no",
            _ => ""
        };
        if (legacy.Length > 0) return legacy;

        var exact = Languages.FirstOrDefault(l => l.CultureName.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (exact != null) return exact.Code;

        string two = culture.TwoLetterISOLanguageName.ToLowerInvariant();
        var byTwo = Languages.FirstOrDefault(l => l.Code.Equals(two, StringComparison.OrdinalIgnoreCase));
        return byTwo?.Code ?? "en";
    }

    public static void Apply(string? code)
    {
        string normalized = Normalize(code);
        if (normalized == "auto") normalized = DetectSystemCode();
        CurrentCode = normalized;

        var option = Languages.FirstOrDefault(l => l.Code.Equals(normalized, StringComparison.OrdinalIgnoreCase));
        CurrentCultureName = option?.CultureName ?? "en";

        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    private static readonly Dictionary<string, HashSet<string>> KnownNamesCache = new();

    // Все переводы указанного ключа — нужно, чтобы находить папки категорий,
    // созданные при другом языке интерфейса.
    public static IReadOnlyCollection<string> KnownNames(string key)
    {
        if (string.IsNullOrEmpty(key)) return Array.Empty<string>();
        lock (KnownNamesCache)
        {
            if (KnownNamesCache.TryGetValue(key, out var cached)) return cached;
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var lang in Languages)
            {
                try
                {
                    string? value = Manager.GetString(key, CultureInfo.GetCultureInfo(lang.CultureName));
                    if (!string.IsNullOrWhiteSpace(value)) set.Add(value.Trim());
                }
                catch { }
            }
            // Имена папок, которые уже есть на диске пользователя с предыдущих версий.
            foreach (string legacy in LegacyNames(key)) set.Add(legacy);
            KnownNamesCache[key] = set;
            return set;
        }
    }

    private static string[] LegacyNames(string key) => key switch
    {
        "CatInstallers" => new[] { "Установщики", "Установщики ПО", "Installers" },
        "CatDocuments" => new[] { "Документы", "Documents" },
        "CatImages" => new[] { "Картинки", "Изображения", "Images", "Pictures" },
        "CatArchives" => new[] { "Архивы", "Archives" },
        "CatVideo" => new[] { "Видео", "Video" },
        "CatAudio" => new[] { "Аудио", "Audio" },
        "CatOther" => new[] { "Прочее", "Другой", "Other", "Misc" },
        _ => Array.Empty<string>()
    };

    public static bool IsKnownName(string key, string name) =>
        !string.IsNullOrWhiteSpace(name) && KnownNames(key).Contains(name.Trim());

    public static string Get(string key, params object[] args)
    {
        string value;
        try
        {
            var culture = CultureInfo.GetCultureInfo(CurrentCultureName);
            value = Manager.GetString(key, culture) ?? Manager.GetString(key, CultureInfo.InvariantCulture) ?? key;
        }
        catch
        {
            value = Manager.GetString(key, CultureInfo.InvariantCulture) ?? key;
        }
        if (args.Length == 0) return value;
        try { return string.Format(cultureForFormat(), value, args); }
        catch { return value; }
    }

    private static IFormatProvider cultureForFormat()
    {
        try { return CultureInfo.GetCultureInfo(CurrentCultureName); }
        catch { return CultureInfo.InvariantCulture; }
    }
}

public static class L
{
    public static string Get(string key, params object[] args) => LocalizationService.Get(key, args);
}
