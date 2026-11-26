using System.IO.Enumeration;
using DownloadSorter.Services;
using DownloadSorter.Models;

namespace DownloadSorter.Models;

// Небольшая хелпер-библиотека путей, общая для мастера, сортировщика и отката.
public static class PathHelper
{
    // Расширения временных файлов браузеров: трогать их нельзя, они ещё скачиваются.
    private static readonly string[] TempExtensions =
        { ".crdownload", ".part", ".partial", ".download", ".!ut" };

    public static string SafeFolderName(string name)
    {
        string fallback = L.Get("CatOther");
        if (string.IsNullOrWhiteSpace(name)) return fallback;
        char[] invalid = Path.GetInvalidFileNameChars();
        var chars = name.Trim().Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        string result = new string(chars).Trim(' ', '.');
        return result.Length == 0 ? fallback : result;
    }

    public static string GetSourceFolder(AppSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.SourceFolder)) return settings.SourceFolder;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    public static string GetDestinationRoot(AppSettings settings)
    {
        string source = GetSourceFolder(settings);
        return settings.DestinationMode switch
        {
            DestinationMode.NextToDownloads => Path.Combine(
                Path.GetDirectoryName(source.TrimEnd(Path.DirectorySeparatorChar)) ?? source,
                "Downloads_Sorted"),
            DestinationMode.Custom when !string.IsNullOrWhiteSpace(settings.CustomDestinationPath)
                => settings.CustomDestinationPath,
            _ => source
        };
    }

    public static string GetUniquePath(string directory, string fileName)
    {
        string candidate = Path.Combine(directory, fileName);
        if (!File.Exists(candidate)) return candidate;

        string name = Path.GetFileNameWithoutExtension(fileName);
        string ext = Path.GetExtension(fileName);
        for (int i = 1; i < 10000; i++)
        {
            candidate = Path.Combine(directory, $"{name} ({i}){ext}");
            if (!File.Exists(candidate)) return candidate;
        }
        return Path.Combine(directory, $"{name} ({Guid.NewGuid():N}){ext}");
    }

    public static string NormalizeExtension(string extension)
    {
        string e = (extension ?? "").Trim().ToLowerInvariant();
        if (e.Length == 0) return "";
        return e[0] == '.' ? e : "." + e;
    }

    public static bool IsTemporaryFile(string path)
    {
        string lower = path.ToLowerInvariant();
        return TempExtensions.Any(e => lower.EndsWith(e, StringComparison.Ordinal));
    }

    public static bool IsExcluded(string filePath, AppSettings settings)
    {
        string source = GetSourceFolder(settings);

        foreach (var rule in settings.Exclusions)
        {
            string value = (rule.Value ?? "").Trim();
            if (value.Length == 0) continue;

            if (rule.Kind == ExclusionKind.FileMask)
            {
                if (FileSystemName.MatchesSimpleExpression(value, Path.GetFileName(filePath), ignoreCase: true))
                    return true;
            }
            else
            {
                string folder = Path.IsPathRooted(value) ? value : Path.Combine(source, value);
                folder = Path.GetFullPath(folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string full = Path.GetFullPath(filePath);
                if (full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                    full.Equals(folder, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
        }
        return false;
    }

    public static bool IsOldInstaller(string filePath, AppSettings settings)
    {
        if (settings.OldInstallerDays <= 0) return false;
        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists) return false;
            DateTime written = info.CreationTime < info.LastWriteTime ? info.CreationTime : info.LastWriteTime;
            return DateTime.Now - written >= TimeSpan.FromDays(settings.OldInstallerDays);
        }
        catch
        {
            return false;
        }
    }

    public static string BuildStructurePreview(AppSettings settings)
    {
        string root = GetDestinationRoot(settings);
        var lines = new List<string> { root };
        var categories = settings.Categories.Where(c => c.Enabled).ToList();
        for (int i = 0; i < categories.Count; i++)
        {
            bool last = i == categories.Count - 1;
            lines.Add($"{(last ? "└─" : "├─")} {PathHelper.SafeFolderName(categories[i].Name)}\\");
        }
        if (categories.Count == 0) lines.Add("└─ " + L.Get("NoCategories"));
        return string.Join(Environment.NewLine, lines);
    }
}
