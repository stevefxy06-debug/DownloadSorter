using System.ComponentModel;

namespace DownloadSorter.Services;

// XAML-источник строк: {Binding Strings[Key], Source={StaticResource Loc}}.
// При смене языка сообщает всем биндингам, что нужно перечитать значения.
public sealed class TranslationSource : INotifyPropertyChanged
{
    public TranslationSource()
    {
        LocalizationService.LanguageChanged += (_, _) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    public TranslationSource Strings => this;

    public string this[string key] => L.Get(key);

    public IReadOnlyList<LanguageOption> Languages
    {
        get
        {
            var list = new List<LanguageOption> { new("auto", "en", L.Get("AutoLanguage")) };
            list.AddRange(LocalizationService.Languages);
            return list;
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}
