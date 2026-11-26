using DownloadSorter.Models;

namespace DownloadSorter.Services;

public sealed class UndoService
{
    private readonly LogStore _log;
    private readonly Action<IEnumerable<string>> _rememberRestored;

    public UndoService(LogStore log, Action<IEnumerable<string>> rememberRestored)
    {
        _log = log;
        _rememberRestored = rememberRestored;
    }

    public string UndoLast()
    {
        var last = _log.GetLastUndoableBatch();
        if (last == null) return L.Get("UndoEmpty");

        var batch = _log.GetBatch(last.BatchId).OrderByDescending(r => r.Timestamp).ToList();
        int restored = 0;
        var restoredPaths = new List<string>();

        foreach (var record in batch)
        {
            try
            {
                if (!File.Exists(record.DestPath)) continue;
                string? dir = Path.GetDirectoryName(record.SourcePath);
                if (string.IsNullOrEmpty(dir)) continue;
                Directory.CreateDirectory(dir);
                string target = PathHelper.GetUniquePath(dir, Path.GetFileName(record.SourcePath));
                File.Move(record.DestPath, target);
                restoredPaths.Add(target);
                restored++;
            }
            catch { /* конфликтующий файл пропускаем, остальные возвращаем */ }
        }

        _log.MarkUndone(last.BatchId);
        _rememberRestored(restoredPaths);
        return L.Get("UndoDone", restored, batch.Count);
    }
}
