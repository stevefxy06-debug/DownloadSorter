namespace DownloadSorter.Models;

// Распознаёт встроенные категории в старых settings.json, где ещё нет NameKey.
public static class BuiltInCategories
{
    public static string Detect(CategoryRule rule)
    {
        if (rule.IsCustom) return "";
        if (rule.IsInstallerCategory) return "CatInstallers";
        if (rule.IsFallback) return "CatOther";

        var ext = new HashSet<string>(
            rule.Extensions.Select(e => e.Trim().ToLowerInvariant()).Where(e => e.Length > 0),
            StringComparer.OrdinalIgnoreCase);

        if (Matches(ext, ".pdf", ".docx", ".xlsx", ".txt", ".pptx")) return "CatDocuments";
        if (Matches(ext, ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg")) return "CatImages";
        if (Matches(ext, ".zip", ".rar", ".7z", ".tar.gz")) return "CatArchives";
        if (Matches(ext, ".mp4", ".mkv", ".avi", ".mov")) return "CatVideo";
        if (Matches(ext, ".mp3", ".wav", ".flac", ".ogg")) return "CatAudio";

        // Запасной вариант: имя — один из известных переводов встроенной категории.
        foreach (string key in new[] { "CatInstallers", "CatDocuments", "CatImages",
                                       "CatArchives", "CatVideo", "CatAudio", "CatOther" })
        {
            if (Services.LocalizationService.IsKnownName(key, rule.Name)) return key;
        }
        return "";
    }

    private static bool Matches(HashSet<string> actual, params string[] expected) =>
        actual.Count == expected.Length && expected.All(actual.Contains);
}
