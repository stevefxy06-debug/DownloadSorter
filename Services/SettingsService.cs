using System.Text.Json;
using System.Text.Json.Serialization;
using DownloadSorter.Models;

namespace DownloadSorter.Services;

public sealed class SettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public string DataDirectory { get; }

    private string SettingsPath => Path.Combine(DataDirectory, "settings.json");

    public SettingsService()
    {
        DataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DownloadSorter");
        Directory.CreateDirectory(DataDirectory);
    }

    public AppSettings Load()
    {
        if (!File.Exists(SettingsPath)) return AppSettings.CreateDefault();
        try
        {
            var json = File.ReadAllText(SettingsPath);
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.CreateDefault();
            Normalize(settings);
            return settings;
        }
        catch
        {
            // Битый файл не должен мешать запуску: сохраняем его для диагностики и стартуем с defaults.
            try { File.Copy(SettingsPath, SettingsPath + ".broken", true); } catch { }
            return AppSettings.CreateDefault();
        }
    }

    public void Save(AppSettings settings)
    {
        Normalize(settings);
        string tmp = SettingsPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tmp, SettingsPath, true);
    }

    private static void Normalize(AppSettings s)
    {
        if (string.IsNullOrWhiteSpace(s.SourceFolder))
            s.SourceFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (s.Categories == null || s.Categories.Count == 0)
            s.Categories = AppSettings.CreateDefault().Categories;
        if (s.Exclusions == null)
            s.Exclusions = new List<ExclusionRule>();
        foreach (var category in s.Categories)
            if (string.IsNullOrEmpty(category.NameKey))
                category.NameKey = BuiltInCategories.Detect(category);
        s.Language = LocalizationService.Normalize(s.Language);
        // «Свой путь» без пути — некорректное состояние: оно означало бы сортировку в те же Загрузки.
        if (s.DestinationMode == DestinationMode.Custom && string.IsNullOrWhiteSpace(s.CustomDestinationPath))
            s.DestinationMode = DestinationMode.InsideDownloads;
        s.StableSeconds = Math.Clamp(s.StableSeconds, 1, 60);
        if (s.OldInstallerDays < 0) s.OldInstallerDays = 30;
    }
}
