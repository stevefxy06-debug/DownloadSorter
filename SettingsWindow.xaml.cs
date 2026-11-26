using System.Windows;
using System.Windows.Forms;
using DownloadSorter.Models;
using DownloadSorter.Services;
using DownloadSorter.ViewModels;

namespace DownloadSorter;

public partial class SettingsWindow : Window
{
    public SettingsWindow(AppSettings settings, Func<AppSettings, PreviewResult> previewProvider,
        Action<AppSettings> onSave, Action restartWizard, Action undo, Action openLog, Action reset)
    {
        InitializeComponent();
        Title = L.Get("SettingsTitle", "DownloadSorter");
        LocalizationService.LanguageChanged += (_, _) => Title = L.Get("SettingsTitle", "DownloadSorter");
        var viewModel = new SettingsViewModel(settings, onSave, restartWizard, undo, openLog, reset, previewProvider)
        {
            BrowseFolder = BrowseFolder,
            Close = Close
        };
        DataContext = viewModel;
    }

    private static string? BrowseFolder(string? initialPath)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = L.Get("ChooseFolder"),
            SelectedPath = initialPath ?? ""
        };
        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.SelectedPath : null;
    }
}
