using System.Threading;
using System.Windows;
using DownloadSorter.Models;
using DownloadSorter.Services;
using DownloadSorter.ViewModels;

namespace DownloadSorter;

public partial class App : System.Windows.Application, ITrayActions
{
    private static Mutex? _singleInstance;
    private static EventWaitHandle? _settingsSignal;
    private static CancellationTokenSource? _ipcCancellation;

    private static string SettingsSignalName => @"Local\DownloadSorter_OpenSettings_" + Environment.UserName;

    private SettingsService _settings = null!;
    private LogStore _log = null!;
    private CategoryFolderService _folderRenamer = null!;
    private FileSorterService _sorter = null!;
    private UndoService _undo = null!;
    private AppSettings _current = null!;

    private DownloadWatcher? _watcher;
    private TrayService? _tray;
    private WizardWindow? _wizard;
    private SettingsWindow? _settingsWindow;
    private LogWindow? _logWindow;
    private OldInstallersWindow? _oldInstallersWindow;

    private readonly Dictionary<string, DateTime> _ignoreUntil = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _ignoreGate = new();

    public bool IsPaused => _watcher?.IsPaused ?? false;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _singleInstance = new Mutex(true, "DownloadSorter_" + Environment.UserName, out bool createdNew);
        if (!createdNew)
        {
            // Программа уже висит в трее: передаём команду ей, а не просто выходим.
            if (e.Args.Any(a => string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase)))
                SignalSettings();
            Shutdown();
            return;
        }

        DispatcherUnhandledException += (_, args) =>
        {
            WriteError(args.Exception);
            args.Handled = true;
        };

        LocalizationService.Initialize("auto");
        _settings = new SettingsService();
        _log = new LogStore(_settings.DataDirectory);
        _folderRenamer = new CategoryFolderService(_log);
        _sorter = new FileSorterService(_log);
        _undo = new UndoService(_log, RememberRestored);
        _current = _settings.Load();
        LocalizationService.Apply(_current.Language);
        _current.ApplyLanguageNames();
        LocalizationService.LanguageChanged += (_, _) => Dispatcher.BeginInvoke(new Action(() =>
        {
            _tray?.RefreshLanguage();
            ApplyFlowDirection();
        }));
        ApplyFlowDirection();
        StartSettingsListener();

        bool openSettings = e.Args.Any(a => string.Equals(a, "--settings", StringComparison.OrdinalIgnoreCase));
        if (!_current.IsConfigured) ShowWizard();
        else
        {
            StartCore();
            if (openSettings) OpenSettings();
        }
    }

    private static void SignalSettings()
    {
        try
        {
            using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, SettingsSignalName);
            signal.Set();
        }
        catch { }
    }

    private void StartSettingsListener()
    {
        try
        {
            _settingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset, SettingsSignalName);
        }
        catch { return; }

        _ipcCancellation = new CancellationTokenSource();
        var token = _ipcCancellation.Token;
        _ = Task.Run(() =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    if (_settingsSignal!.WaitOne(500))
                        Dispatcher.BeginInvoke((Action)OpenSettings);
                }
                catch (ObjectDisposedException) { break; }
                catch { }
            }
        });
    }

    private void ShowWizard()
    {
        var wizard = new WizardWindow(
            Volatile.Read(ref _current),
            settings => _sorter.Preview(settings),
            CompleteWizard);
        _wizard = wizard;
        wizard.Closed += (_, _) =>
        {
            _wizard = null;
            if (!Volatile.Read(ref _current).IsConfigured) Shutdown();
        };
        wizard.Show();
        ApplyFlowDirection();
    }

    private void ApplyFolderRename(AppSettings previous, AppSettings next)
    {
        try
        {
            var result = _folderRenamer.RenameForLanguage(previous, next);
            if (result.RenamedFolders > 0 || result.MovedFiles > 0)
                _tray?.Notify(L.Get("Languages"), result.Summary);
        }
        catch (Exception ex) { WriteError(ex); }
    }

    private void CompleteWizard(AppSettings settings, bool sortExisting)
    {
        ApplyFolderRename(Volatile.Read(ref _current), settings);
        _settings.Save(settings);
        Volatile.Write(ref _current, settings);

        if (sortExisting)
        {
            try
            {
                var records = _sorter.SortExisting(settings);
                OfferDeletion(records, settings);
            }
            catch (Exception ex) { ReportError(ex); }
        }

        StartCore();
        _wizard?.Close();
    }

    private void ApplyFlowDirection()
    {
        var flow = LocalizationService.IsRightToLeft
            ? System.Windows.FlowDirection.RightToLeft
            : System.Windows.FlowDirection.LeftToRight;
        foreach (Window window in Windows) window.FlowDirection = flow;
    }

    private void StartCore()
    {
        var settings = Volatile.Read(ref _current);
        try { AutostartService.Set(settings.AutoStart); }
        catch (Exception ex) { WriteError(ex); }

        RestartWatcher();
        _tray ??= new TrayService(this);
        _tray.RefreshPause(IsPaused);
        _tray.Notify("DownloadSorter", L.Get("NotifyActive"));
    }

    private void RestartWatcher()
    {
        var settings = Volatile.Read(ref _current);
        _watcher?.Dispose();
        _watcher = new DownloadWatcher(
            PathHelper.GetSourceFolder(settings),
            settings.StableSeconds,
            OnStableFile,
            ReportError)
        {
            WatchEnabled = settings.WatchFolder
        };
        if (settings.WatchFolder) _watcher.ScanExisting();
    }

    private void OnStableFile(string path)
    {
        var settings = Volatile.Read(ref _current);
        if (!settings.WatchFolder || IsIgnored(path) || !File.Exists(path)) return;
        try
        {
            var record = _sorter.MoveOne(path, settings, Guid.NewGuid().ToString("N"));
            if (record != null && FileSorterService.ShouldOfferDeletion(settings, record))
                OfferDeletion(new[] { record }, settings);
        }
        catch (Exception ex) { ReportError(ex); }
    }

    private void OfferDeletion(IEnumerable<MoveRecord> records, AppSettings settings)
    {
        var items = records
            .Where(r => FileSorterService.ShouldOfferDeletion(settings, r) && File.Exists(r.DestPath))
            .Select(r => new OldInstallerItem
            {
                Path = r.DestPath,
                AgeDays = (int)Math.Floor((DateTime.Now - File.GetCreationTime(r.DestPath)).TotalDays)
            })
            .ToList();
        if (items.Count == 0) return;

        Dispatcher.Invoke(() =>
        {
            _tray?.Notify(L.Get("NotifyOldTitle"),
                L.Get("NotifyOld", items.Count, settings.OldInstallerDays),
                () => ShowOldInstallers(items));
            ShowOldInstallers(items);
        });
    }

    private void ShowOldInstallers(List<OldInstallerItem> items)
    {
        if (_oldInstallersWindow != null) return;
        var window = new OldInstallersWindow(items, DeleteInstallers);
        _oldInstallersWindow = window;
        window.Closed += (_, _) => _oldInstallersWindow = null;
        window.Show();
        ApplyFlowDirection();
    }

    private void DeleteInstallers(List<string> paths)
    {
        int deleted = 0;
        foreach (string path in paths)
        {
            try
            {
                if (!File.Exists(path)) continue;
                File.Delete(path);
                _log.AddDeletion(path, L.Get("CatInstallers"));
                deleted++;
            }
            catch (Exception ex) { WriteError(ex); }
        }
        _tray?.Notify(L.Get("NotifyDeletedTitle"), L.Get("NotifyDeleted", deleted));
    }

    public void OpenSettings()
    {
        Dispatcher.Invoke(() =>
        {
            if (_settingsWindow != null) { _settingsWindow.Activate(); return; }
            var window = new SettingsWindow(
                Volatile.Read(ref _current),
                _sorter.Preview,
                SaveSettings,
                RestartWizard,
                UndoLast,
                OpenLog,
                ResetSorting);
            _settingsWindow = window;
            window.Closed += (_, _) => _settingsWindow = null;
            window.Show();
            ApplyFlowDirection();
        });
    }

    private void SaveSettings(AppSettings settings)
    {
        LocalizationService.Apply(settings.Language);
        ApplyFolderRename(Volatile.Read(ref _current), settings);
        _settings.Save(settings);
        Volatile.Write(ref _current, settings);
        try { AutostartService.Set(settings.AutoStart); }
        catch (Exception ex) { WriteError(ex); }
        RestartWatcher();
        _tray?.RefreshPause(IsPaused);
        _settingsWindow?.Close();
    }

    private void RestartWizard()
    {
        _settingsWindow?.Close();
        ShowWizard();
    }

    public void OpenLog()
    {
        Dispatcher.Invoke(() =>
        {
            if (_logWindow != null) { _logWindow.Activate(); return; }
            var window = new LogWindow(_log, UndoLast);
            _logWindow = window;
            window.Closed += (_, _) => _logWindow = null;
            window.Show();
            ApplyFlowDirection();
        });
    }

    public void TogglePause()
    {
        if (_watcher == null) return;
        _watcher.IsPaused = !_watcher.IsPaused;
        _tray?.RefreshPause(_watcher.IsPaused);
        _tray?.Notify(_watcher.IsPaused ? L.Get("NotifyPauseTitle") : L.Get("NotifyResumeTitle"),
            _watcher.IsPaused ? L.Get("NotifyPause") : L.Get("NotifyResume"));
    }

    public void UndoLast()
    {
        string message = _undo.UndoLast();
        if (_logWindow?.DataContext is LogViewModel vm) vm.RefreshCommand.Execute(null);
        _tray?.Notify(L.Get("NotifyUndoTitle"), message);
    }

    public void ResetSorting()
    {
        var answer = System.Windows.MessageBox.Show(
            L.Get("ResetConfirm1") + "\n\n" + L.Get("ResetConfirm2"),
            L.Get("NotifyResetTitle"), System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Warning);
        if (answer != System.Windows.MessageBoxResult.Yes) return;

        try
        {
            var result = _sorter.ResetAll(Volatile.Read(ref _current));
            if (_logWindow?.DataContext is LogViewModel vm) vm.RefreshCommand.Execute(null);
            _tray?.Notify(L.Get("NotifyResetTitle"), result.Summary);
            System.Windows.MessageBox.Show(result.Summary, L.Get("NotifyResetTitle"),
                System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
        }
        catch (Exception ex) { ReportError(ex); }
    }

    public void ExitApp()
    {
        _watcher?.Dispose();
        _watcher = null;
        _tray?.Dispose();
        _tray = null;
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _ipcCancellation?.Cancel();
        _settingsSignal?.Dispose();
        _ipcCancellation?.Dispose();
        _watcher?.Dispose();
        _tray?.Dispose();
        _singleInstance?.Dispose();
        base.OnExit(e);
    }

    private void RememberRestored(IEnumerable<string> paths)
    {
        lock (_ignoreGate)
        {
            DateTime expiry = DateTime.Now.AddSeconds(45);
            foreach (string path in paths) _ignoreUntil[path] = expiry;
        }
    }

    private bool IsIgnored(string path)
    {
        lock (_ignoreGate)
        {
            foreach (var key in _ignoreUntil.Keys.Where(k => _ignoreUntil[k] < DateTime.Now).ToList())
                _ignoreUntil.Remove(key);
            return _ignoreUntil.ContainsKey(path);
        }
    }

    private void ReportError(Exception ex)
    {
        WriteError(ex);
        Dispatcher.Invoke(() => _tray?.Notify(L.Get("NotifyErrorTitle", "DownloadSorter"), ex.Message));
    }

    private void WriteError(Exception ex)
    {
        try
        {
            string path = Path.Combine(_settings.DataDirectory, "errors.log");
            File.AppendAllText(path, $"{DateTime.Now:dd.MM.yyyy HH:mm:ss} {ex}{Environment.NewLine}");
        }
        catch { }
    }
}
