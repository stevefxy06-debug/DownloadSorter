using Microsoft.Win32;

namespace DownloadSorter.Services;

public static class AutostartService
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DownloadSorter";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string value && value.Length > 0;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, true);
        if (key == null) return;
        if (!enabled)
        {
            key.DeleteValue(ValueName, false);
            return;
        }

        string exe = Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? "";
        if (exe.Length == 0) return;
        key.SetValue(ValueName, $"\"{exe}\"", RegistryValueKind.String);
    }
}
