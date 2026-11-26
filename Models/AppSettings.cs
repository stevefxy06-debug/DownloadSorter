using System.Text.Json.Serialization;
using DownloadSorter.Services;

namespace DownloadSorter.Models;

public enum DestinationMode
{
    InsideDownloads = 0,
    NextToDownloads = 1,
    Custom = 2
}

public enum InstallersAction
{
    Move = 0,
    Leave = 1
}

public enum ExclusionKind
{
    Folder = 0,
    FileMask = 1
}

public sealed class CategoryRule : BindableBase
{
    private string _name = "";
    private bool _enabled = true;

    public string Name
    {
        get => _name;
        set { if (SetProperty(ref _name, value)) OnPropertyChanged(nameof(FolderName)); }
    }

    public List<string> Extensions { get; set; } = new();

    public bool Enabled
    {
        get => _enabled;
        set => SetProperty(ref _enabled, value);
    }

    public bool IsCustom { get; set; }
    public bool IsInstallerCategory { get; set; }
    public bool IsFallback { get; set; }

    // Ключ ресурса для встроенных категорий. Свои категории его не имеют и не переводятся.
    public string NameKey { get; set; } = "";

    [JsonIgnore]
    public bool IsBuiltIn => !IsCustom && !string.IsNullOrEmpty(NameKey);

    [JsonIgnore]
    public string FolderName => PathHelper.SafeFolderName(Name);

    public void ApplyLanguageName()
    {
        if (!IsBuiltIn) return;
        // Не перезаписываем имя, которое пользователь изменил вручную.
        if (Name.Equals(L.Get(NameKey), StringComparison.OrdinalIgnoreCase) ||
            LocalizationService.IsKnownName(NameKey, Name))
            Name = L.Get(NameKey);
    }

    [JsonIgnore]
    public string ExtensionsDisplay => Extensions.Count == 0 ? L.Get("FallbackExtensions") : string.Join(", ", Extensions);

    public CategoryRule CloneForEdit() => new()
    {
        Name = Name,
        Extensions = new List<string>(Extensions),
        Enabled = Enabled,
        IsCustom = IsCustom,
        IsInstallerCategory = IsInstallerCategory,
        IsFallback = IsFallback,
        NameKey = NameKey
    };
}

public sealed class ExclusionRule : BindableBase
{
    private string _value = "";

    public ExclusionKind Kind { get; set; }

    public string Value
    {
        get => _value;
        set { if (SetProperty(ref _value, value)) OnPropertyChanged(nameof(Display)); }
    }

    [JsonIgnore]
    public string Display => Kind == ExclusionKind.Folder
        ? L.Get("FolderLabel", Value)
        : L.Get("MaskLabel", Value);
}

public sealed class AppSettings
{
    public string Language { get; set; } = "auto";
    public bool IsConfigured { get; set; }
    public string SourceFolder { get; set; } = "";
    public DestinationMode DestinationMode { get; set; } = DestinationMode.InsideDownloads;
    public string CustomDestinationPath { get; set; } = "";

    public List<CategoryRule> Categories { get; set; } = new();

    public InstallersAction InstallersAction { get; set; } = InstallersAction.Move;
    public bool OfferDeleteOldInstallers { get; set; } = true;
    public int OldInstallerDays { get; set; } = 30;

    public List<ExclusionRule> Exclusions { get; set; } = new();

    public bool AutoStart { get; set; } = true;
    public bool WatchFolder { get; set; } = true;
    public int StableSeconds { get; set; } = 5;

    public static AppSettings CreateDefault()
    {
        string downloads = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        return new AppSettings
        {
            Language = "auto",
            IsConfigured = false,
            SourceFolder = downloads,
            DestinationMode = DestinationMode.InsideDownloads,
            CustomDestinationPath = "",
            Categories = new List<CategoryRule>
            {
                new() { Name = L.Get("CatInstallers"), NameKey = "CatInstallers", Extensions = new() { ".exe", ".msi", ".msix" }, IsInstallerCategory = true },
                new() { Name = L.Get("CatDocuments"), NameKey = "CatDocuments", Extensions = new() { ".pdf", ".docx", ".xlsx", ".txt", ".pptx" } },
                new() { Name = L.Get("CatImages"), NameKey = "CatImages", Extensions = new() { ".png", ".jpg", ".jpeg", ".gif", ".webp", ".svg" } },
                new() { Name = L.Get("CatArchives"), NameKey = "CatArchives", Extensions = new() { ".zip", ".rar", ".7z", ".tar.gz" } },
                new() { Name = L.Get("CatVideo"), NameKey = "CatVideo", Extensions = new() { ".mp4", ".mkv", ".avi", ".mov" } },
                new() { Name = L.Get("CatAudio"), NameKey = "CatAudio", Extensions = new() { ".mp3", ".wav", ".flac", ".ogg" } },
                new() { Name = L.Get("CatOther"), NameKey = "CatOther", Extensions = new(), IsFallback = true }
            },
            InstallersAction = InstallersAction.Move,
            OfferDeleteOldInstallers = true,
            OldInstallerDays = 30,
            Exclusions = new List<ExclusionRule>(),
            AutoStart = true,
            WatchFolder = true,
            StableSeconds = 5
        };
    }

    public void ApplyLanguageNames()
    {
        foreach (var category in Categories) category.ApplyLanguageName();
    }

    public AppSettings Clone()
    {
        return new AppSettings
        {
            IsConfigured = IsConfigured,
            SourceFolder = SourceFolder,
            DestinationMode = DestinationMode,
            CustomDestinationPath = CustomDestinationPath,
            Categories = Categories.Select(c => new CategoryRule
            {
                Name = c.Name,
                Extensions = new List<string>(c.Extensions),
                Enabled = c.Enabled,
                IsCustom = c.IsCustom,
                IsInstallerCategory = c.IsInstallerCategory,
                IsFallback = c.IsFallback,
                NameKey = c.NameKey
            }).ToList(),
            InstallersAction = InstallersAction,
            OfferDeleteOldInstallers = OfferDeleteOldInstallers,
            OldInstallerDays = OldInstallerDays,
            Exclusions = Exclusions.Select(e => new ExclusionRule { Kind = e.Kind, Value = e.Value }).ToList(),
            AutoStart = AutoStart,
            WatchFolder = WatchFolder,
            StableSeconds = StableSeconds
        };
    }
}
