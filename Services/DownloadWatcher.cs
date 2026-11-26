using System.Collections.Concurrent;
using System.IO;
using DownloadSorter.Models;
using Timer = System.Threading.Timer;

namespace DownloadSorter.Services;

// Следит за появлением файлов и перемещает их только после того,
// как размер не менялся N секунд (защита от недокачанных файлов).
public sealed class DownloadWatcher : IDisposable
{
    private sealed class Pending
    {
        public long LastSize = -1;
        public int StableTicks;
    }

    private readonly FileSystemWatcher _watcher = new();
    private readonly ConcurrentDictionary<string, Pending> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Timer _timer;
    private readonly int _stableSeconds;
    private readonly Action<string> _onStable;
    private readonly Action<Exception> _onError;
    private int _processing;
    private bool _paused;
    private bool _watchEnabled = true;
    private bool _disposed;

    public DownloadWatcher(string folder, int stableSeconds, Action<string> onStable, Action<Exception> onError)
    {
        _stableSeconds = Math.Clamp(stableSeconds, 1, 60);
        _onStable = onStable;
        _onError = onError;

        if (Directory.Exists(folder))
        {
            _watcher.Path = folder;
            _watcher.Filter = "*";
            _watcher.IncludeSubdirectories = false;
            _watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size;
            _watcher.Created += (_, e) => Enqueue(e.FullPath);
            _watcher.Renamed += (_, e) => Enqueue(e.FullPath);
            _watcher.Error += (_, e) => Report(e.GetException());
        }

        _timer = new Timer(Tick, null, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1));
        ApplyState();
    }

    public bool IsPaused
    {
        get => _paused;
        set { _paused = value; ApplyState(); }
    }

    public bool WatchEnabled
    {
        get => _watchEnabled;
        set { _watchEnabled = value; ApplyState(); }
    }

    public void ScanExisting()
    {
        if (!Directory.Exists(_watcher.Path)) return;
        try
        {
            foreach (string file in Directory.EnumerateFiles(_watcher.Path, "*", SearchOption.TopDirectoryOnly))
                Enqueue(file);
        }
        catch (Exception ex) { Report(ex); }
    }

    private void Enqueue(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || PathHelper.IsTemporaryFile(path)) return;
        _pending.TryAdd(path, new Pending());
    }

    private void Tick(object? state)
    {
        if (_disposed || _paused || !_watchEnabled) return;
        if (Interlocked.Exchange(ref _processing, 1) == 1) return;
        try
        {
            foreach (var pair in _pending)
            {
                string path = pair.Key;
                var pending = pair.Value;
                try
                {
                    if (!File.Exists(path)) { _pending.TryRemove(path, out _); continue; }
                    long size = new FileInfo(path).Length;
                    if (size == pending.LastSize) pending.StableTicks++;
                    else { pending.LastSize = size; pending.StableTicks = 0; }

                    if (pending.StableTicks >= _stableSeconds && _pending.TryRemove(path, out _))
                        Task.Run(() => _onStable(path));
                }
                catch (IOException) { /* файл ещё занят — подождём следующий тик */ }
                catch (UnauthorizedAccessException) { _pending.TryRemove(path, out _); }
            }
        }
        finally { Interlocked.Exchange(ref _processing, 0); }
    }

    private void ApplyState()
    {
        if (_disposed) return;
        try { _watcher.EnableRaisingEvents = _watchEnabled; }
        catch (Exception ex) { Report(ex); }
    }

    private void Report(Exception? ex)
    {
        if (ex != null) _onError(ex);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _timer.Dispose();
        _watcher.Dispose();
    }
}
