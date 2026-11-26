using System.Text.Json;
using System.Text.Json.Serialization;
using DownloadSorter.Models;

namespace DownloadSorter.Services;

// Лог операций в JSON (ТЗ допускает SQLite или JSON): без внешних NuGet-пакетов,
// с атомарной записью и блокировкой для фонового потока сортировщика.
public sealed class LogStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly object _gate = new();
    private readonly string _path;
    private readonly List<MoveRecord> _records = new();

    public LogStore(string dataDirectory)
    {
        Directory.CreateDirectory(dataDirectory);
        _path = Path.Combine(dataDirectory, "moves.json");
        if (!File.Exists(_path)) return;
        try
        {
            var loaded = JsonSerializer.Deserialize<List<MoveRecord>>(File.ReadAllText(_path), JsonOptions);
            if (loaded != null) _records.AddRange(loaded);
        }
        catch
        {
            try { File.Copy(_path, _path + ".broken", true); } catch { }
        }
    }

    public IReadOnlyList<MoveRecord> GetAll()
    {
        lock (_gate) return _records.OrderByDescending(r => r.Timestamp).ToList();
    }

    public void Add(MoveRecord record)
    {
        lock (_gate)
        {
            _records.Add(record);
            SaveUnsafe();
        }
    }

    public void AddRange(IEnumerable<MoveRecord> records)
    {
        lock (_gate)
        {
            _records.AddRange(records);
            SaveUnsafe();
        }
    }

    public List<MoveRecord> GetBatch(string batchId)
    {
        lock (_gate) return _records.Where(r => r.BatchId == batchId).ToList();
    }

    public MoveRecord? GetLastUndoableBatch()
    {
        lock (_gate) return _records.LastOrDefault(r => !r.Undone && !r.IsDeletion);
    }

    public void MarkUndone(string batchId)
    {
        lock (_gate)
        {
            foreach (var record in _records.Where(r => r.BatchId == batchId)) record.Undone = true;
            SaveUnsafe();
        }
    }

    public void AddDeletion(string path, string category)
    {
        Add(new MoveRecord
        {
            BatchId = Guid.NewGuid().ToString("N"),
            SourcePath = path,
            DestPath = "(удалено после подтверждения)",
            Category = category,
            IsDeletion = true
        });
    }

    // Перезапись путей и названий категорий после переименования папок при смене языка.
    // Откат продолжает работать, потому что DestPath/SourcePath остаются согласованными.
    public void Rewrite(Func<string, string> rewritePath, Func<string, string> rewriteCategory)
    {
        lock (_gate)
        {
            foreach (var record in _records)
            {
                record.SourcePath = rewritePath(record.SourcePath);
                record.DestPath = rewritePath(record.DestPath);
                record.Category = rewriteCategory(record.Category);
            }
            SaveUnsafe();
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _records.Clear();
            SaveUnsafe();
        }
    }

    private void SaveUnsafe()
    {
        string tmp = _path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_records, JsonOptions));
        File.Move(tmp, _path, true);
    }
}
