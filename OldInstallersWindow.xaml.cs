using System.Windows;
using DownloadSorter.Services;
using DownloadSorter.ViewModels;

namespace DownloadSorter;

public partial class OldInstallersWindow : Window
{
    public OldInstallersWindow(IEnumerable<OldInstallerItem> items, Action<List<string>> onDelete)
    {
        InitializeComponent();
        Title = L.Get("OldTitle");
        LocalizationService.LanguageChanged += (_, _) => Title = L.Get("OldTitle");
        DataContext = new OldInstallersViewModel(items, paths => { onDelete(paths); Close(); }, Close);
    }
}
