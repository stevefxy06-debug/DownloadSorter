using System.Security.Cryptography;
using DownloadSorter.Models;

namespace DownloadSorter.Services;

public sealed class FileSorterService
{
    private readonly LogStore _log;

    public FileSorterService(LogStore log) => _log = log;

    public PreviewResult Preview(AppSettings settings)
    {
        var result = new PreviewResult();
        string source = PathHelper.GetSourceFolder(settings);
        string root = PathHelper.GetDestinationRoot(settings);
        var planned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!Directory.Exists(source)) return result;

        IEnumerable<string> files;
        try { files = Directory.EnumerateFiles(source, "*", SearchOption.TopDirectoryOnly).ToList(); }
        catch { return result; }

        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            if (PathHelper.IsTemporaryFile(file))
            {
                result.Entries.Add(new PreviewEntry { FileName = name, SourcePath = file, Note = L.Get("NoteTemp") });
                continue;
            }
            if (PathHelper.IsExcluded(file, settings))
            {
                result.Entries.Add(new PreviewEntry { FileName = name, SourcePath = file, Note = L.Get("NoteExcluded") });
                continue;
            }

            var category = CategoryResolver.Resolve(file, settings);
            if (category == null || (category.IsInstallerCategory && settings.InstallersAction == InstallersAction.Leave))
            {
                result.Entries.Add(new PreviewEntry
                {
                    FileName = name,
                    SourcePath = file,
                    CategoryName = category?.Name ?? "—",
                    Note = category?.IsInstallerCategory == true ? L.Get("NoteInstallersUntouched") : L.Get("NoteNoCategory")
                });
                continue;
            }

            string destDir = Path.Combine(root, category.FolderName);
            string dest = PathHelper.GetUniquePath(destDir, name);
            int suffix = 1;
            while (planned.Contains(dest))
            {
                string stem = Path.GetFileNameWithoutExtension(name);
                dest = PathHelper.GetUniquePath(destDir, $"{stem} ({suffix}){Path.GetExtension(name)}");
                suffix++;
            }
            planned.Add(dest);

            bool oldInstaller = settings.OfferDeleteOldInstallers &&
                                category.IsInstallerCategory &&
                                PathHelper.IsOldInstaller(file, settings);

            result.Entries.Add(new PreviewEntry
            {
                FileName = name,
                SourcePath = file,
                DestinationPath = dest,
                CategoryName = category.Name,
                WillMove = true,
                IsOldInstaller = oldInstaller,
                Note = oldInstaller ? L.Get("NoteOldInstaller") : ""
            });
        }

        return result;
    }

    public List<MoveRecord> SortExisting(AppSettings settings)
    {
        var batchId = Guid.NewGuid().ToString("N");
        var records = new List<MoveRecord>();
        foreach (var entry in Preview(settings).Entries.Where(e => e.WillMove))
        {
            var record = MoveOne(entry.SourcePath, settings, batchId);
            if (record != null) records.Add(record);
        }
        // MoveOne уже пишет каждую операцию в лог — повторно добавлять партию нельзя.
        return records;
    }

    public MoveRecord? MoveOne(string source, AppSettings settings, string batchId)
    {
        if (!File.Exists(source) || PathHelper.IsTemporaryFile(source) || PathHelper.IsExcluded(source, settings))
            return null;

        var category = CategoryResolver.Resolve(source, settings);
        if (category == null) return null;
        if (category.IsInstallerCategory && settings.InstallersAction == InstallersAction.Leave) return null;

        string destDir = Path.Combine(PathHelper.GetDestinationRoot(settings), category.FolderName);
        Directory.CreateDirectory(destDir);
        string dest = PathHelper.GetUniquePath(destDir, Path.GetFileName(source));

        MoveFileSafe(source, dest);

        var record = new MoveRecord
        {
            BatchId = batchId,
            SourcePath = source,
            DestPath = dest,
            Category = category.Name
        };
        _log.Add(record);
        return record;
    }

    // «Сбросить сортировку»: вернуть файлы из управляемых папок категорий обратно в Загрузки
    // и удалить только те папки, которые после этого пусты. Чужие папки не трогаются.
    public ResetResult ResetAll(AppSettings settings)
    {
        var result = new ResetResult();
        string source = PathHelper.GetSourceFolder(settings);

        // Файлы могли быть разложены при другом режиме назначения, поэтому смотрим
        // во всех местах, где вообще могут лежать управляемые папки категорий.
        var roots = new List<string>();
        void AddRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (roots.Any(r => string.Equals(r, path, StringComparison.OrdinalIgnoreCase))) return;
            roots.Add(path);
        }
        AddRoot(Path.GetFullPath(source));
        AddRoot(Path.GetFullPath(PathHelper.GetDestinationRoot(settings)));
        string parent = Path.GetDirectoryName(source.TrimEnd(Path.DirectorySeparatorChar)) ?? source;
        AddRoot(Path.GetFullPath(Path.Combine(parent, "Downloads_Sorted")));

        string batchId = Guid.NewGuid().ToString("N");
        var folderNames = settings.Categories
            .SelectMany(c => LocalizationService.KnownNames(c.NameKey).Append(c.Name))
            .Select(PathHelper.SafeFolderName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (string root in roots)
        {
            if (!Directory.Exists(root)) continue;

            foreach (string folderName in folderNames)
            {
                string dir = Path.Combine(root, folderName);
                if (!Directory.Exists(dir)) continue;
                if (string.Equals(Path.GetFullPath(dir), Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase)) continue;

                List<string> files;
                try { files = Directory.EnumerateFiles(dir, "*", SearchOption.TopDirectoryOnly).ToList(); }
                catch { result.SkippedFolders++; continue; }

                foreach (string file in files)
                {
                    try
                    {
                        string dest = PathHelper.GetUniquePath(source, Path.GetFileName(file));
                        MoveFileSafe(file, dest);
                        _log.Add(new MoveRecord
                        {
                            BatchId = batchId,
                            SourcePath = file,
                            DestPath = dest,
                            Category = L.Get("ResetSorting")
                        });
                        result.Moved++;
                    }
                    catch { result.Failed++; }
                }

                try
                {
                    if (!Directory.EnumerateFileSystemEntries(dir).Any())
                    {
                        Directory.Delete(dir);
                        result.RemovedFolders++;
                    }
                }
                catch { }
            }
        }

        return result;
    }

    public static bool ShouldOfferDeletion(AppSettings settings, MoveRecord record)
    {
        if (!settings.OfferDeleteOldInstallers || settings.OldInstallerDays <= 0) return false;
        var category = settings.Categories.FirstOrDefault(c =>
            c.Name.Equals(record.Category, StringComparison.OrdinalIgnoreCase));
        return category?.IsInstallerCategory == true && PathHelper.IsOldInstaller(record.DestPath, settings);
    }

    internal static void MoveFileSafe(string source, string dest)
    {
        bool sameVolume = string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(dest), StringComparison.OrdinalIgnoreCase);
        if (sameVolume)
        {
            WithRetries(() => File.Move(source, dest));
            return;
        }

        // Между дисками File.Move не работает: копируем, проверяем хэш и только потом удаляем оригинал.
        WithRetries(() => File.Copy(source, dest, false));
        if (!FilesEqual(source, dest))
        {
            try { File.Delete(dest); } catch { }
            throw new IOException(L.Get("CopyCheckFailed", source));
        }
        WithRetries(() => File.Delete(source));
    }

    private static void WithRetries(Action action)
    {
        for (int attempt = 0; attempt < 4; attempt++)
        {
            try { action(); return; }
            catch (IOException) when (attempt < 3) { Thread.Sleep(200 * (attempt + 1)); }
        }
        action();
    }

    private static bool FilesEqual(string first, string second)
    {
        var a = new FileInfo(first);
        var b = new FileInfo(second);
        if (a.Length != b.Length) return false;
        using var streamA = File.OpenRead(first);
        using var streamB = File.OpenRead(second);
        return SHA256.HashData(streamA).SequenceEqual(SHA256.HashData(streamB));
    }
}
