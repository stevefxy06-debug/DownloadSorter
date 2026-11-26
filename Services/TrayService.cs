using System.Windows.Forms;

namespace DownloadSorter.Services;

public interface ITrayActions
{
    bool IsPaused { get; }
    void OpenSettings();
    void OpenLog();
    void TogglePause();
    void UndoLast();
    void ResetSorting();
    void ExitApp();
}

public sealed class TrayService : IDisposable
{
    private readonly ITrayActions _actions;
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;
    private ToolStripMenuItem _pauseItem = null!;
    private Action? _balloonClick;

    public TrayService(ITrayActions actions)
    {
        _actions = actions;
        _menu = new ContextMenuStrip();
        RebuildMenu();

        _icon = new NotifyIcon
        {
            Icon = IconHelper.Create(),
            ContextMenuStrip = _menu,
            Visible = true
        };
        RefreshLanguage();
        _icon.DoubleClick += (_, _) => actions.OpenSettings();
        _icon.BalloonTipClicked += (_, _) => _balloonClick?.Invoke();
    }

    private void RebuildMenu()
    {
        _menu.Items.Clear();
        _menu.Items.Add(L.Get("TraySettings"), null, (_, _) => _actions.OpenSettings());
        _menu.Items.Add(L.Get("TrayLog"), null, (_, _) => _actions.OpenLog());
        _pauseItem = new ToolStripMenuItem(
            _actions.IsPaused ? L.Get("TrayResume") : L.Get("TrayPause"),
            null, (_, _) => _actions.TogglePause());
        _menu.Items.Add(_pauseItem);
        _menu.Items.Add(L.Get("TrayUndo"), null, (_, _) => _actions.UndoLast());
        _menu.Items.Add(L.Get("TrayReset"), null, (_, _) => _actions.ResetSorting());
        _menu.Items.Add(new ToolStripSeparator());
        _menu.Items.Add(L.Get("TrayExit"), null, (_, _) => _actions.ExitApp());
    }

    public void RefreshLanguage()
    {
        RebuildMenu();
        _icon.Text = L.Get("TrayText", "DownloadSorter");
    }

    public void RefreshPause(bool paused)
    {
        _pauseItem.Text = paused ? L.Get("TrayResume") : L.Get("TrayPause");
    }

    public void Notify(string title, string text, Action? onClick = null)
    {
        _balloonClick = onClick;
        _icon.ShowBalloonTip(10000, title, text, ToolTipIcon.Info);
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
    }
}
