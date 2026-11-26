using System.Windows;
using DownloadSorter.Services;
using DownloadSorter.ViewModels;

namespace DownloadSorter;

public partial class LogWindow : Window
{
    public LogWindow(LogStore log, Action undo)
    {
        InitializeComponent();
        Title = L.Get("LogTitle", "DownloadSorter");
        LocalizationService.LanguageChanged += (_, _) => Title = L.Get("LogTitle", "DownloadSorter");
        DataContext = new LogViewModel(log, undo, Close);
    }
}
