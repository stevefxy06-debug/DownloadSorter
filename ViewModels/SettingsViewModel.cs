using System.Collections.ObjectModel;
using DownloadSorter.Models;
using DownloadSorter.Services;
using DestinationModeEnum = DownloadSorter.Models.DestinationMode;

namespace DownloadSorter.ViewModels;

public sealed class CategoryEditItem : BindableBase
{
    private string _name = "";
    private bool _enabled = true;
    private string _extensionsText = "";

    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public bool Enabled { get => _enabled; set => SetProperty(ref _enabled, value); }
    public string ExtensionsText { get => _extensionsText; set => SetProperty(ref _extensionsText, value); }

    public bool IsCustom { get; set; }
    public bool IsInstallerCategory { get; set; }
    public bool IsFallback { get; set; }
    public string NameKey { get; set; } = "";

    public void ApplyLanguageName()
    {
        if (string.IsNullOrEmpty(NameKey) || IsCustom) return;
        if (Name.Equals(L.Get(NameKey), StringComparison.OrdinalIgnoreCase) ||
            LocalizationService.IsKnownName(NameKey, Name))
            Name = L.Get(NameKey);
    }

    public static CategoryEditItem From(CategoryRule rule) => new()
    {
        Name = rule.Name,
        Enabled = rule.Enabled,
        ExtensionsText = string.Join(", ", rule.Extensions),
        IsCustom = rule.IsCustom,
        IsInstallerCategory = rule.IsInstallerCategory,
        IsFallback = rule.IsFallback,
        NameKey = rule.NameKey
    };
}

public sealed class SettingsViewModel : BindableBase
{
    private readonly AppSettings _original;
    private readonly Action<AppSettings> _onSave;
    private readonly Func<AppSettings, PreviewResult> _previewProvider;
    private DestinationModeEnum _destinationMode;
    private string _language = "auto";
    private string _customPath = "";
    private string _newCategoryName = "";
    private string _newCategoryExtensions = "";
    private string _newExclusionValue = "";
    private bool _offerDeleteOld;
    private int _oldInstallerDays = 30;
    private bool _autoStart;
    private bool _watchFolder = true;
    private int _stableSeconds = 5;
    private string _previewSummary = "";

    public SettingsViewModel(
        AppSettings current,
        Action<AppSettings> onSave,
        Action restartWizard,
        Action undo,
        Action openLog,
        Action reset,
        Func<AppSettings, PreviewResult> previewProvider)
    {
        _original = current.Clone();
        _onSave = onSave;
        _previewProvider = previewProvider;

        _language = _original.Language;
        _destinationMode = _original.DestinationMode;
        _customPath = _original.CustomDestinationPath;
        _offerDeleteOld = _original.OfferDeleteOldInstallers;
        _oldInstallerDays = _original.OldInstallerDays;
        _autoStart = _original.AutoStart;
        _watchFolder = _original.WatchFolder;
        _stableSeconds = _original.StableSeconds;

        Categories = new ObservableCollection<CategoryEditItem>(_original.Categories.Select(CategoryEditItem.From));
        Exclusions = new ObservableCollection<ExclusionRule>(
            _original.Exclusions.Select(e => new ExclusionRule { Kind = e.Kind, Value = e.Value }));

        SaveCommand = new RelayCommand(_ => _onSave(BuildSettings()));
        CancelCommand = new RelayCommand(_ => Close?.Invoke());
        RestartWizardCommand = new RelayCommand(_ => restartWizard());
        UndoCommand = new RelayCommand(_ => undo());
        ResetCommand = new RelayCommand(_ => reset());
        OpenLogCommand = new RelayCommand(_ => openLog());
        ShowPreviewCommand = new RelayCommand(_ =>
        {
            try
            {
                var preview = _previewProvider(BuildSettings());
                PreviewSummary = L.Get("PreviewPlan", preview.FilesToMove, preview.Skipped, preview.OldInstallers);
            }
            catch (Exception ex) { PreviewSummary = L.Get("PreviewSettingsError", ex.Message); }
        });
        BrowseDestinationCommand = new RelayCommand(_ =>
        {
            string? path = BrowseFolder?.Invoke(CustomPath);
            if (path != null) CustomPath = path;
        });
        AddCategoryCommand = new RelayCommand(_ =>
        {
            if (string.IsNullOrWhiteSpace(NewCategoryName)) return;
            Categories.Add(new CategoryEditItem
            {
                Name = NewCategoryName.Trim(),
                ExtensionsText = NewCategoryExtensions,
                Enabled = true,
                IsCustom = true
            });
            NewCategoryName = "";
            NewCategoryExtensions = "";
        });
        RemoveCategoryCommand = new RelayCommand(p => { if (p is CategoryEditItem item) Categories.Remove(item); });
        AddMaskExclusionCommand = new RelayCommand(_ =>
        {
            if (string.IsNullOrWhiteSpace(NewExclusionValue)) return;
            Exclusions.Add(new ExclusionRule { Kind = ExclusionKind.FileMask, Value = NewExclusionValue.Trim() });
            NewExclusionValue = "";
        });
        AddFolderExclusionCommand = new RelayCommand(_ =>
        {
            string? path = BrowseFolder?.Invoke("");
            if (!string.IsNullOrWhiteSpace(path))
                Exclusions.Add(new ExclusionRule { Kind = ExclusionKind.Folder, Value = path });
        });
        RemoveExclusionCommand = new RelayCommand(p => { if (p is ExclusionRule rule) Exclusions.Remove(rule); });
    }

    public Action? Close { get; set; }
    public Func<string?, string?>? BrowseFolder { get; set; }

    public ObservableCollection<CategoryEditItem> Categories { get; }
    public ObservableCollection<ExclusionRule> Exclusions { get; }

    public RelayCommand SaveCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand RestartWizardCommand { get; }
    public RelayCommand UndoCommand { get; }
    public RelayCommand ResetCommand { get; }
    public RelayCommand OpenLogCommand { get; }
    public RelayCommand ShowPreviewCommand { get; }
    public RelayCommand BrowseDestinationCommand { get; }
    public RelayCommand AddCategoryCommand { get; }
    public RelayCommand RemoveCategoryCommand { get; }
    public RelayCommand AddMaskExclusionCommand { get; }
    public RelayCommand AddFolderExclusionCommand { get; }
    public RelayCommand RemoveExclusionCommand { get; }

    public string Language
    {
        get => _language;
        set
        {
            if (!SetProperty(ref _language, value)) return;
            LocalizationService.Apply(value);
            foreach (var category in Categories) category.ApplyLanguageName();
            _previewSummary = "";
            OnPropertyChanged(nameof(PreviewSummary));
        }
    }

    public DestinationModeEnum DestinationMode
    {
        get => _destinationMode;
        set => SetProperty(ref _destinationMode, value);
    }

    public string DestNextToText => L.Get("DestNextTo", "Downloads_Sorted");
    public string AddMaskExampleText => L.Get("AddMaskExample", "*.torrent");

    public bool IsInsideDownloads
    {
        get => DestinationMode == DestinationModeEnum.InsideDownloads;
        set { if (value) DestinationMode = DestinationModeEnum.InsideDownloads; }
    }

    public bool IsNextToDownloads
    {
        get => DestinationMode == DestinationModeEnum.NextToDownloads;
        set { if (value) DestinationMode = DestinationModeEnum.NextToDownloads; }
    }

    public bool IsCustomDestination
    {
        get => DestinationMode == DestinationModeEnum.Custom;
        set { if (value) DestinationMode = DestinationModeEnum.Custom; }
    }

    public string CustomPath { get => _customPath; set => SetProperty(ref _customPath, value); }
    public string NewCategoryName { get => _newCategoryName; set => SetProperty(ref _newCategoryName, value); }
    public string NewCategoryExtensions { get => _newCategoryExtensions; set => SetProperty(ref _newCategoryExtensions, value); }
    public string NewExclusionValue { get => _newExclusionValue; set => SetProperty(ref _newExclusionValue, value); }

    public bool MoveInstallers
    {
        get => _original.InstallersAction == InstallersAction.Move;
        set { if (value) { _original.InstallersAction = InstallersAction.Move; OnPropertyChanged(nameof(MoveInstallers)); OnPropertyChanged(nameof(LeaveInstallers)); } }
    }

    public bool LeaveInstallers
    {
        get => _original.InstallersAction == InstallersAction.Leave;
        set { if (value) { _original.InstallersAction = InstallersAction.Leave; OnPropertyChanged(nameof(MoveInstallers)); OnPropertyChanged(nameof(LeaveInstallers)); } }
    }

    public bool OfferDeleteOld { get => _offerDeleteOld; set => SetProperty(ref _offerDeleteOld, value); }
    public int OldInstallerDays { get => _oldInstallerDays; set => SetProperty(ref _oldInstallerDays, Math.Max(0, value)); }
    public bool AutoStart { get => _autoStart; set => SetProperty(ref _autoStart, value); }
    public bool WatchFolder { get => _watchFolder; set => SetProperty(ref _watchFolder, value); }
    public int StableSeconds { get => _stableSeconds; set => SetProperty(ref _stableSeconds, Math.Clamp(value, 1, 60)); }
    public string PreviewSummary { get => _previewSummary; private set => SetProperty(ref _previewSummary, value); }
    public string SourceFolder => PathHelper.GetSourceFolder(_original);
    public string SourceInfoText => L.Get("SourceInfo", SourceFolder);

    public AppSettings BuildSettings()
    {
        return new AppSettings
        {
            Language = Language,
            IsConfigured = true,
            SourceFolder = PathHelper.GetSourceFolder(_original),
            DestinationMode = DestinationMode,
            CustomDestinationPath = CustomPath.Trim(),
            Categories = Categories.Select(i => new CategoryRule
            {
                Name = i.Name.Trim(),
                Extensions = ParseExtensions(i.ExtensionsText),
                Enabled = i.Enabled,
                IsCustom = i.IsCustom,
                IsInstallerCategory = i.IsInstallerCategory,
                IsFallback = i.IsFallback,
                NameKey = i.NameKey
            }).ToList(),
            InstallersAction = _original.InstallersAction,
            OfferDeleteOldInstallers = OfferDeleteOld,
            OldInstallerDays = OldInstallerDays,
            Exclusions = Exclusions.ToList(),
            AutoStart = AutoStart,
            WatchFolder = WatchFolder,
            StableSeconds = StableSeconds
        };
    }

    private static List<string> ParseExtensions(string text)
    {
        return (text ?? "")
            .Split(new[] { ',', ';', ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(PathHelper.NormalizeExtension)
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
