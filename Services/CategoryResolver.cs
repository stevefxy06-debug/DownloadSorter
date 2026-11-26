using DownloadSorter.Models;

namespace DownloadSorter.Services;

public static class CategoryResolver
{
    // Пользовательские категории имеют приоритет над встроенными; "Прочее" — всегда последний шанс.
    public static CategoryRule? Resolve(string filePath, AppSettings settings)
    {
        string lower = filePath.ToLowerInvariant();

        var ordered = settings.Categories
            .Where(c => c.Enabled)
            .OrderByDescending(c => c.IsCustom)
            .ThenBy(c => c.IsFallback)
            .ToList();

        foreach (var category in ordered.Where(c => !c.IsFallback))
        {
            foreach (var ext in category.Extensions
                         .Select(PathHelper.NormalizeExtension)
                         .Where(e => e.Length > 0)
                         .OrderByDescending(e => e.Length))
            {
                if (lower.EndsWith(ext, StringComparison.Ordinal)) return category;
            }
        }

        return ordered.FirstOrDefault(c => c.IsFallback);
    }

    public static bool IsInstaller(CategoryRule? category) => category?.IsInstallerCategory == true;
}
