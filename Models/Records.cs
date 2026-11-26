using System.Text.Json.Serialization;
using DownloadSorter.Services;

namespace DownloadSorter.Models;

public sealed class MoveRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string BatchId { get; set; } = "";
    public string SourcePath { get; set; } = "";
    public string DestPath { get; set; } = "";
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;
    public string Category { get; set; } = "";
    public bool Undone { get; set; }
    public bool IsDeletion { get; set; }

    [JsonIgnore]
    public string Status => IsDeletion ? L.Get("StatusDeleted") : Undone ? L.Get("StatusUndone") : L.Get("StatusMoved");

    [JsonIgnore]
    public string TimeDisplay => Timestamp.ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
}

public sealed class PreviewEntry
{
    public string FileName { get; set; } = "";
    public string SourcePath { get; set; } = "";
    public string DestinationPath { get; set; } = "";
    public string CategoryName { get; set; } = "—";
    public string Note { get; set; } = "";
    public bool WillMove { get; set; }
    public bool IsOldInstaller { get; set; }
}

public sealed class PreviewResult
{
    public List<PreviewEntry> Entries { get; } = new();
    public int FilesToMove => Entries.Count(e => e.WillMove);
    public int OldInstallers => Entries.Count(e => e.IsOldInstaller);
    public int Skipped => Entries.Count(e => !e.WillMove);
}

public sealed class ResetResult
{
    public int Moved { get; set; }
    public int RemovedFolders { get; set; }
    public int Failed { get; set; }
    public int SkippedFolders { get; set; }

    public string Summary =>
        L.Get("ResetSummary", Moved, RemovedFolders) +
        (Failed > 0 ? " " + L.Get("ResetSummaryFailed", Failed) : "") +
        (SkippedFolders > 0 ? " " + L.Get("ResetSummarySkipped", SkippedFolders) : "");
}

public sealed class PreviewMove
{
    public string SourcePath { get; set; } = "";
    public string DestinationPath { get; set; } = "";
    public string CategoryName { get; set; } = "";
}
