using System.ComponentModel;
using System.Runtime.CompilerServices;
using DownloadSorter.Services;

namespace DownloadSorter.Models;

public abstract class BindableBase : INotifyPropertyChanged
{
    protected BindableBase()
    {
        LocalizationService.LanguageChanged += (_, _) => RaiseAllPropertiesChanged();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        if (propertyName != null) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected void RaiseAllPropertiesChanged() =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
}
