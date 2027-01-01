using System.Diagnostics;
using Microsoft.Win32;

namespace Prybin.App.Services;

public static class ContextMenuService
{
    private const string LegacyWildcardShellKeyPath = @"Software\Classes\*\shell\Prybin";
    private static readonly string[] SupportedExtensions =
    [
        ".pdf", ".docx", ".pptx", ".xlsx", ".epub", ".odt", ".odp", ".ods"
    ];

    private static string GetShellKeyPath(string ext) => $@"Software\Classes\SystemFileAssociations\{ext}\shell\Prybin";
    private static string GetCommandKeyPath(string ext) => $@"Software\Classes\SystemFileAssociations\{ext}\shell\Prybin\command";

    public static bool IsRegistered()
    {
        foreach (var ext in SupportedExtensions)
        {
            using var key = Registry.CurrentUser.OpenSubKey(GetShellKeyPath(ext), writable: false);
            if (key is not null)
            {
                return true;
            }
        }

        return false;
    }

    public static void SetRegistered(bool enabled, bool directExtract, string menuLabel)
    {
        Registry.CurrentUser.DeleteSubKeyTree(LegacyWildcardShellKeyPath, throwOnMissingSubKey: false);

        if (!enabled)
        {
            foreach (var ext in SupportedExtensions)
            {
                Registry.CurrentUser.DeleteSubKeyTree(GetShellKeyPath(ext), throwOnMissingSubKey: false);
            }
            return;
        }

        var exePath = Process.GetCurrentProcess().MainModule?.FileName;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return;
        }

        var args = directExtract ? "--extract-now \"%1\"" : "\"%1\"";
        foreach (var ext in SupportedExtensions)
        {
            using var shellKey = Registry.CurrentUser.CreateSubKey(GetShellKeyPath(ext));
            shellKey.SetValue(null, menuLabel);
            shellKey.SetValue("Icon", $"\"{exePath}\",0");

            using var cmdKey = Registry.CurrentUser.CreateSubKey(GetCommandKeyPath(ext));
            cmdKey.SetValue(null, $"\"{exePath}\" {args}");
        }
    }
}
