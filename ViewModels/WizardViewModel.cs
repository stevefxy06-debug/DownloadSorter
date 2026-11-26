using System.Collections.ObjectModel;
using System.ComponentModel;
using DownloadSorter.Models;
using DownloadSorter.Services;
using DestinationModeEnum = DownloadSorter.Models.DestinationMode;

namespace DownloadSorter.ViewModels;

public sealed class WizardViewModel : BindableBase
{
    private readonly AppSettings _original;
    private readonly Func<AppSettings, PreviewResult> _previewProvider;
    private readonly Action<AppSettings, bool> _onApply;

    private int _step = 1;
    private string _language = "auto";
    private DestinationMode _destinationMode;
    private string _customPath = "";
    private string _structurePreview = "";
    private string _newCategoryName = "";
    private string _newCategoryExtensions = "";
    private bool _offerDeleteOld = true;
    private int _oldInstallerDays = 30;
    private string _newExclusionValue = "";
    private string _previewSummary = "";
    private bool _sortExistingFiles = true;

    public WizardViewModel(
        AppSettings initial,
        Func<AppSettings, PreviewResult> previewProvider,
        Action<AppSettings, bool> onApply)
    {
        _original = initial.Clone();
        _previewProvider = previewProvider;
        _onApply = onApply;

        _language = _original.Language;
        _previewSummary = L.Get("PreviewHint", L.Get("ShowPreview"));
        _destinationMode = _original.DestinationMode;
        _customPath = _original.CustomDestinationPath;
        _offerDeleteOld = _original.OfferDeleteOldInstallers;
        _oldInstallerDays = _original.OldInstallerDays;

        Categories = new ObservableCollection<CategoryRule>(
            _original.Categories.Select(c => c.CloneForEdit()));
        Exclusions = new ObservableCollection<ExclusionRule>(
            _original.Exclusions.Select(e => new ExclusionRule { Kind = e.Kind, Value = e.Value }));

        foreach (var category in Categories) category.PropertyChanged += (_, _) => UpdateStructure();
        Categories.CollectionChanged += (_, _) => UpdateStructure();

        NextCommand = new RelayCommand(_ => GoNext());
        BackCommand = new RelayCommand(_ => GoBack());
        ApplyCommand = new RelayCommand(_ => _onApply(BuildSettings(), SortExistingFiles));
        ShowPreviewCommand = new RelayCommand(_ => RunPreview());
        BrowseDestinationCommand = new RelayCommand(_ =>
        {
            string? path = BrowseFolder?.Invoke(CustomPath);
            if (path != null) { CustomPath = path; UpdateStructure(); }
        });
        AddCategoryCommand = new RelayCommand(_ =>
        {
            if (string.IsNullOrWhiteSpace(NewCategoryName)) return;
            var category = new CategoryRule
            {
                Name = NewCategoryName.Trim(),
                Extensions = ParseExtensions(NewCategoryExtensions),
                IsCustom = true,
                Enabled = true
            };
            category.PropertyChanged += (_, _) => UpdateStructure();
            Categories.Add(category);
            NewCategoryName = "";
            NewCategoryExtensions = "";
        });
        RemoveCategoryCommand = new RelayCommand(p =>
        {
            if (p is CategoryRule category) Categories.Remove(category);
        });
        AddMaskExclusionCommand = new RelayCommand(_ =>
        {
            string mask = NewExclusionValue.Trim();
            if (mask.Length == 0) return;
            Exclusions.Add(new ExclusionRule { Kind = ExclusionKind.FileMask, Value = mask });
            NewExclusionValue = "";
        });
        AddFolderExclusionCommand = new RelayCommand(_ =>
        {
            string? path = BrowseFolder?.Invoke("");
            if (string.IsNullOrWhiteSpace(path)) return;
            Exclusions.Add(new ExclusionRule { Kind = ExclusionKind.Folder, Value = path });
        });
        RemoveExclusionCommand = new RelayCommand(p =>
        {
            if (p is ExclusionRule rule) Exclusions.Remove(rule);
        });

        UpdateStructure();
    }

    // Подставляется окном мастера: выбор папки через FolderBrowserDialog.
    public Func<string?, string?>? BrowseFolder { get; set; }

    public ObservableCollection<CategoryRule> Categories { get; }
    public ObservableCollection<ExclusionRule> Exclusions { get; }
    public ObservableCollection<PreviewEntry> PreviewEntries { get; } = new();

    public RelayCommand NextCommand { get; }
    public RelayCommand BackCommand { get; }
    public RelayCommand ApplyCommand { get; }
    public RelayCommand ShowPreviewCommand { get; }
    public RelayCommand BrowseDestinationCommand { get; }
    public RelayCommand AddCategoryCommand { get; }
    public RelayCommand RemoveCategoryCommand { get; }
    public RelayCommand AddMaskExclusionCommand { get; }
    public RelayCommand AddFolderExclusionCommand { get; }
    public RelayCommand RemoveExclusionCommand { get; }

    public int Step
    {
        get => _step;
        private set
        {
            if (SetProperty(ref _step, value))
            {
                foreach (var name in new[] { nameof(IsStep1), nameof(IsStep2), nameof(IsStep3),
                             nameof(IsStep4), nameof(IsStep5), nameof(IsStep6), nameof(CanGoNext), nameof(CanGoBack),
                             nameof(StepTitle), nameof(NextText) })
                    OnPropertyChanged(name);
            }
        }
    }

    public bool IsStep1 => Step == 1;
    public bool IsStep2 => Step == 2;
    public bool IsStep3 => Step == 3;
    public bool IsStep4 => Step == 4;
    public bool IsStep5 => Step == 5;
    public bool IsStep6 => Step == 6;
    public bool CanGoNext => Step < 6;
    public bool CanGoBack => Step > 1;
    public string NextText => L.Get("Next");
    public string StepTitle => Step switch
    {
        1 => L.Get("Step1Title"),
        2 => L.Get("Step2Title"),
        3 => L.Get("Step3Title"),
        4 => L.Get("Step4Title"),
        5 => L.Get("Step5Title"),
        _ => L.Get("Step6Title")
    };

    public string Language
    {
        get => _language;
        set
        {
            if (!SetProperty(ref _language, value)) return;
            LocalizationService.Apply(value);
            foreach (var category in Categories) category.ApplyLanguageName();
            UpdateStructure();
            _previewSummary = L.Get("PreviewHint", L.Get("ShowPreview"));
            OnPropertyChanged(nameof(PreviewSummary));
        }
    }

    public DestinationMode DestinationMode
    {
        get => _destinationMode;
        set { if (SetProperty(ref _destinationMode, value)) UpdateStructure(); }
    }

    public string DestNextToText => L.Get("DestNextTo", "Downloads_Sorted");
    public string CategoriesHintText => L.Get("CategoriesHint", L.Get("CatOther"));
    public string DeleteSafetyText => L.Get("DeleteSafety", L.Get("Delete"), L.Get("KeepAll"));
    public string ExclusionExampleText => L.Get("ExclusionExample", @"Downloads\Projects\", "*.torrent");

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

    public string CustomPath
    {
        get => _customPath;
        set { if (SetProperty(ref _customPath, value)) UpdateStructure(); }
    }

    public string StructurePreview
    {
        get => _structurePreview;
        private set => SetProperty(ref _structurePreview, value);
    }

    public string NewCategoryName
    {
        get => _newCategoryName;
        set => SetProperty(ref _newCategoryName, value);
    }

    public string NewCategoryExtensions
    {
        get => _newCategoryExtensions;
        set => SetProperty(ref _newCategoryExtensions, value);
    }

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

    public bool OfferDeleteOld
    {
        get => _offerDeleteOld;
        set => SetProperty(ref _offerDeleteOld, value);
    }

    public int OldInstallerDays
    {
        get => _oldInstallerDays;
        set => SetProperty(ref _oldInstallerDays, Math.Max(0, value));
    }

    public string NewExclusionValue
    {
        get => _newExclusionValue;
        set => SetProperty(ref _newExclusionValue, value);
    }

    public string PreviewSummary
    {
        get => _previewSummary;
        private set => SetProperty(ref _previewSummary, value);
    }

    public bool SortExistingFiles
    {
        get => _sortExistingFiles;
        set => SetProperty(ref _sortExistingFiles, value);
    }

    public string SourceFolder => PathHelper.GetSourceFolder(_original);

    private void GoNext()
    {
        if (Step >= 6) return;
        Step++;
        if (Step == 6) RunPreview();
    }

    private void GoBack()
    {
        if (Step <= 1) return;
        Step--;
        if (Step == 2) UpdateStructure();
    }

    public AppSettings BuildSettings()
    {
        return new AppSettings
        {
            Language = Language,
            IsConfigured = true,
            SourceFolder = PathHelper.GetSourceFolder(_original),
            DestinationMode = DestinationMode,
            CustomDestinationPath = CustomPath.Trim(),
            Categories = Categories.ToList(),
            InstallersAction = _original.InstallersAction,
            OfferDeleteOldInstallers = OfferDeleteOld,
            OldInstallerDays = OldInstallerDays,
            Exclusions = Exclusions.ToList(),
            AutoStart = _original.AutoStart,
            WatchFolder = _original.WatchFolder,
            StableSeconds = _original.StableSeconds
        };
    }

    private void RunPreview()
    {
        try
        {
            var preview = _previewProvider(BuildSettings());
            PreviewEntries.Clear();
            foreach (var entry in preview.Entries) PreviewEntries.Add(entry);
            string deletion = OfferDeleteOld
                ? " " + L.Get("PreviewSummaryDeleted", preview.OldInstallers, OldInstallerDays)
                : " " + L.Get("PreviewSummaryNoDeletion");
            PreviewSummary = L.Get("PreviewSummary", preview.FilesToMove, preview.Skipped) + deletion;
        }
        catch (Exception ex)
        {
            PreviewSummary = L.Get("PreviewError", ex.Message);
        }
    }

    private void UpdateStructure()
    {
        try { StructurePreview = PathHelper.BuildStructurePreview(BuildSettings()); }
        catch { StructurePreview = ""; }
    }

    private static List<string> ParseExtensions(string input)
    {
        return (input ?? "")
            .Split(new[] { ',', ';', ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)
            .Select(PathHelper.NormalizeExtension)
            .Where(e => e.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }
}
