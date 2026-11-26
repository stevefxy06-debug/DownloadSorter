using System.Windows;
using System.Windows.Forms;
using DownloadSorter.Models;
using DownloadSorter.Services;
using DownloadSorter.ViewModels;

namespace DownloadSorter;

public partial class WizardWindow : Window
{
    public WizardWindow(AppSettings settings, Func<AppSettings, PreviewResult> previewProvider,
        Action<AppSettings, bool> onApply)
    {
        InitializeComponent();
        Title = L.Get("WizardTitle", "DownloadSorter");
        LocalizationService.LanguageChanged += (_, _) => Title = L.Get("WizardTitle", "DownloadSorter");
        var viewModel = new WizardViewModel(settings, previewProvider, onApply)
        {
            BrowseFolder = BrowseFolder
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
