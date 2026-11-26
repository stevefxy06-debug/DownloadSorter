# DownloadSorter

A small Windows 10/11 tray utility that automatically moves newly downloaded files into category folders inside (or next to) your `Downloads` folder. Written in C# / .NET 8 / WPF with WinForms tray integration and **no NuGet dependencies**.

[Download the latest release](../../releases/latest) · [Report an issue](../../issues)

---

## What it does

1. You run the app once and complete a short 6-step setup wizard.
2. The app watches your `Downloads` folder. When a download finishes, the file is silently moved into a folder such as `Documents`, `Images`, `Archives`, `Installers`, `Video`, `Audio` or `Other`.
3. Everything is logged, reversible and configurable from the system tray.

It never deletes anything automatically. Old installers are only *offered* for deletion with explicit **Delete selected** / **Keep all** buttons.

---

## Quick start (no build required)

1. Download `DownloadSorter.exe` from the [latest release](../../releases/latest). It is a single file (about 1.2 MB).
2. Copy it anywhere and run it. There is no installer and no extra folders — all 67 translations are built into the executable. The **.NET 8 Desktop Runtime** must be installed on the PC (it is already present if you can build the project from source).
3. Complete the wizard (see below). Afterwards the app minimizes to the tray and starts automatically with Windows unless you disable that option.

Two useful launch modes:

```text
DownloadSorter.exe            start / stay in tray, sort existing files
DownloadSorter.exe --settings open Settings immediately
```

If the app is already running, `--settings` signals the running instance instead of starting a second copy.

---

## The setup wizard (6 steps)

| Step | What you choose |
| --- | --- |
| 1. Language | Interface language (67 languages, or **Auto** = detect from your system). You can change it later at any time. |
| 2. Destination | **Inside Downloads** (creates subfolders in `Downloads`), **Next to Downloads** (creates `Downloads_Sorted`), or a **Custom** folder. |
| 3. Categories | Enable/disable built-in categories and rename them if you like. |
| 4. Custom rules | Add your own categories with file extensions, e.g. `*.jar`; custom categories have priority over built-in ones. |
| 5. Behavior | What to do with installers (move or leave them), how old an installer must be to be offered for deletion, exclusions (whole folders or name masks like `*.torrent`), autostart, folder watching and the "stable size" delay in seconds. |
| 6. Preview | See exactly what will happen before anything is moved, then apply. |

The preview is also available at any time from Settings. Preview never moves files.

---

## Everyday use

### System tray icon

Right-click the star icon in the tray:

- **Open settings**
- **Open log**
- **Pause / Resume**
- **Undo last sorting**
- **Reset sorting**
- **Exit**

Normal moves are silent. Notifications are only shown for important events and errors.

### Settings window

Everything from the wizard can be changed later, plus a **Languages** tab, a stability-delay setting, **Restart wizard**, **Reset sorting** and **Undo last sorting**. Launching the exe with `--settings` opens this window directly.

### Sorting behavior

- A file is moved only after its size stops changing for N seconds (5 by default), so partially downloaded files are not touched. Browser download tails (`.crdownload`, `.part`, `.partial`, `.download`, `.!ut`) are always skipped.
- Moving within the same drive uses `File.Move`; across drives it uses copy + size/SHA-256 verification + delete of the original.
- If a file with the same name already exists, the new one gets a ` (1)`, ` (2)`, … suffix. Existing files are never overwritten.
- Exclusions can be a folder (absolute or relative to `Downloads`) or a filename mask such as `*.torrent`.
- `Other` is the fallback category. If you disable a category, its files stay where they are.

### Installers and deletion

Installers (`exe`, `msi`, `msix`) can be moved into `Installers` or left alone. If "offer deletion of old installers" is enabled, a window appears with **Delete selected** and **Keep all**. There is no automatic deletion and no recycle-bin bypass: deletion is always an explicit user action.

### Undo and reset

- **Undo last sorting** returns the files from the last batch to their original locations. Restored paths are ignored by the watcher for 45 seconds so they are not immediately sorted again.
- **Reset sorting** returns files from the managed category folders back into `Downloads`, deletes only category folders that became empty, and leaves unrelated folders untouched. Settings and the log are preserved. The reset itself is logged and can be undone.
- Reset looks in all possible destinations (inside `Downloads`, next to it and the legacy `Downloads_Sorted`), so it still works if you changed the destination mode after sorting.

---

## Languages and folder names

The interface is available in 67 languages; English is the source language. The first launch uses your system language, and you can override it on wizard step 1 or in Settings → **Languages**. Switching applies immediately, without a restart. Arabic and Hebrew use right-to-left layout.

**Built-in category folders follow the selected language.** After you change the language and click **Save**, folders like `Documents` / `Документы` / `Dokumente` are renamed on disk, files are moved into the new folders and the move log is updated, so Undo and Reset keep working. Folders you created yourself are never renamed. For compatibility, the app also recognizes older folder names created by previous versions.

---

## Where data is stored

All application data is in `%APPDATA%\DownloadSorter\`:

| File | Purpose |
| --- | --- |
| `settings.json` | Language, destination, categories, exclusions, watcher and autostart options |
| `moves.json` | Move log used by Undo and Reset |
| `errors.log` | Written only if an error occurs |
| `*.broken` | Backup copies of corrupted settings/log files |

Autostart is implemented as a `DownloadSorter` entry in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` and can be disabled in Settings.

---

## Build from source

Requirements: Windows 10/11 and .NET SDK 8.0.

```bat
dotnet build -c Release
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeAllContentForSelfExtract=true -p:DebugType=None
```

The result is a single file:

```text
bin\Release\net8.0-windows\win-x64\publish\DownloadSorter.exe
```

The translation files in `Resources/` are embedded into the executable, so no satellite folders are produced.

---

## Project structure

- `App.xaml` / `App.xaml.cs` — entry point, service wiring, tray, window lifecycle and single-instance handling.
- `Models/` — settings, categories, exclusions, log and preview records.
- `Services/` — settings/log storage, sorting, watcher, undo, autostart, tray, localization and legacy-folder migration.
- `Resources/Strings*.resx` — UI translations (neutral English plus 66 cultures), embedded into the exe at build time.
- `ViewModels/` — wizard, settings, log and old-installer window state.
- `WizardWindow`, `SettingsWindow`, `LogWindow`, `OldInstallersWindow` — WPF windows.

---

## Limitations

Windows only. Sorting is based on file extensions and names; there is no cloud-sync awareness and no macOS/Linux support. There is no MSI installer — the release is a portable self-contained executable. Files are never deleted automatically.
