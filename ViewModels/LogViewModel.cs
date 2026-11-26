using System.Collections.ObjectModel;
using DownloadSorter.Models;
using DownloadSorter.Services;

namespace DownloadSorter.ViewModels;

public sealed class LogViewModel : BindableBase
{
    private readonly LogStore _log;

    public LogViewModel(LogStore log, Action undo, Action close)
    {
        _log = log;
        RefreshCommand = new RelayCommand(_ => Refresh());
        UndoCommand = new RelayCommand(_ => undo());
        CloseCommand = new RelayCommand(_ => close());
        ClearCommand = new RelayCommand(_ =>
        {
            _log.Clear();
            Refresh();
        });
        Refresh();
    }

    public ObservableCollection<MoveRecord> Records { get; } = new();
    public RelayCommand RefreshCommand { get; }
    public RelayCommand UndoCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand CloseCommand { get; }

    private void Refresh()
    {
        Records.Clear();
        foreach (var record in _log.GetAll()) Records.Add(record);
    }
}
