using System.Collections.ObjectModel;
using System.ComponentModel;
using DownloadSorter.Services;

namespace DownloadSorter.ViewModels;

public sealed class OldInstallerItem : INotifyPropertyChanged
{
    private bool _isSelected = true;

    public OldInstallerItem()
    {
        LocalizationService.LanguageChanged += (_, _) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(AgeText)));
    }

    public string Path { get; set; } = "";
    public string Name => System.IO.Path.GetFileName(Path);
    public int AgeDays { get; set; }
    public string AgeText => L.Get("DaysShort", AgeDays);

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value) return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed class OldInstallersViewModel
{
    private readonly Action<List<string>> _delete;
    private readonly Action _close;

    public OldInstallersViewModel(IEnumerable<OldInstallerItem> items, Action<List<string>> delete, Action close)
    {
        _delete = delete;
        _close = close;
        Items = new ObservableCollection<OldInstallerItem>(items);
        DeleteCommand = new RelayCommand(_ => _delete(Items.Where(i => i.IsSelected).Select(i => i.Path).ToList()));
        KeepCommand = new RelayCommand(_ => _close());
    }

    public ObservableCollection<OldInstallerItem> Items { get; }
    public RelayCommand DeleteCommand { get; }
    public RelayCommand KeepCommand { get; }
}
