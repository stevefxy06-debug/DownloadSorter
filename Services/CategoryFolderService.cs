using DownloadSorter.Models;

namespace DownloadSorter.Services;

public sealed record FolderRenameResult(int RenamedFolders, int MovedFiles, int Failed, string Summary);

// При смене языка встроенные категории получают новые имена. Это сервис переносит
// уже существующие файлы из папок со старым именем в папки с новым и правит лог,
// чтобы откат и сброс продолжали работать.
public sealed class CategoryFolderService
{
    private readonly LogStore _log;

    public CategoryFolderService(LogStore log) => _log = log;

    public FolderRenameResult RenameForLanguage(AppSettings before, AppSettings after)
    {
        var namePairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var oldCategory in before.Categories)
        {
            if (!oldCategory.IsBuiltIn) continue;
            var newCategory = after.Categories.FirstOrDefault(c => c.NameKey == oldCategory.NameKey);
            if (newCategory == null) continue;

            string oldName = PathHelper.SafeFolderName(oldCategory.Name);
            string newName = PathHelper.SafeFolderName(newCategory.Name);
            if (oldName.Equals(newName, StringComparison.OrdinalIgnoreCase)) continue;
            if (!namePairs.ContainsKey(oldName)) namePairs[oldName] = newName;
        }

        if (namePairs.Count == 0)
            return new FolderRenameResult(0, 0, 0, "");

        var roots = new List<string>();
        void AddRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            string full;
            try { full = Path.GetFullPath(path); } catch { return; }
            if (roots.Any(r => string.Equals(r, full, StringComparison.OrdinalIgnoreCase))) return;
            roots.Add(full);
        }

        string source = PathHelper.GetSourceFolder(before);
        AddRoot(source);
        AddRoot(PathHelper.GetDestinationRoot(before));
        AddRoot(PathHelper.GetSourceFolder(after));
        AddRoot(PathHelper.GetDestinationRoot(after));
        string parent = Path.GetDirectoryName(source.TrimEnd(Path.DirectorySeparatorChar)) ?? source;
        AddRoot(Path.Combine(parent, "Downloads_Sorted"));

        var pathPairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var categoryPairs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var category in after.Categories.Where(c => c.IsBuiltIn))
        {
            string newName = PathHelper.SafeFolderName(category.Name);
            foreach (string known in LocalizationService.KnownNames(category.NameKey))
                categoryPairs[known] = newName;
            categoryPairs[category.Name] = newName;
        }

        int renamed = 0, moved = 0, failed = 0;

        foreach (string root in roots)
        {
            if (!Directory.Exists(root)) continue;

            foreach (var pair in namePairs)
            {
                string oldDir = Path.Combine(root, pair.Key);
                if (!Directory.Exists(oldDir)) continue;
                if (string.Equals(Path.GetFullPath(oldDir), Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase))
                    continue;

                string newDir = Path.Combine(root, pair.Value);
                try { Directory.CreateDirectory(newDir); }
                catch { failed++; continue; }

                List<string> files;
                try { files = Directory.EnumerateFiles(oldDir, "*", SearchOption.TopDirectoryOnly).ToList(); }
                catch { failed++; continue; }

                foreach (string file in files)
                {
                    try
                    {
                        string dest = PathHelper.GetUniquePath(newDir, Path.GetFileName(file));
                        FileSorterService.MoveFileSafe(file, dest);
                        moved++;
                    }
                    catch { failed++; }
                }

                // Вложенные папки — чужие данные, переносим только если их ещё нет на новом месте.
                foreach (string subDir in Directory.EnumerateDirectories(oldDir).ToList())
                {
                    string target = Path.Combine(newDir, Path.GetFileName(subDir));
                    try
                    {
                        if (Directory.Exists(target)) continue;
                        Directory.Move(subDir, target);
                    }
                    catch { failed++; }
                }

                try
                {
                    if (!Directory.EnumerateFileSystemEntries(oldDir).Any())
                    {
                        Directory.Delete(oldDir);
                        renamed++;
                    }
                }
                catch { }

                pathPairs[Path.GetFullPath(oldDir)] = Path.GetFullPath(newDir);
            }
        }

        if (pathPairs.Count > 0 || categoryPairs.Count > 0)
        {
            string RewritePath(string path)
            {
                if (string.IsNullOrEmpty(path)) return path;
                foreach (var pair in pathPairs)
                {
                    if (path.StartsWith(pair.Key + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        return pair.Value + path.Substring(pair.Key.Length);
                }
                return path;
            }

            string RewriteCategory(string category) =>
                categoryPairs.TryGetValue(category, out var value) ? value : category;

            try { _log.Rewrite(RewritePath, RewriteCategory); }
            catch { failed++; }
        }

        string summary = L.Get("FolderRenameSummary", renamed, moved, failed);
        return new FolderRenameResult(renamed, moved, failed, summary);
    }

}
