using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Prybin.App.Services;

public sealed class AppSettings
{
    public bool IsTopmost { get; set; }
    public bool MinimizeToTray { get; set; }
    public bool StartWithWindows { get; set; }
    public string Theme { get; set; } = "system";
    public string SmallIconPreset { get; set; } = "5kb_50px";
    public bool UseFixedOutputDirectory { get; set; }
    public string FixedOutputDirectory { get; set; } = string.Empty;
    public bool SkipSmallIcons { get; set; } = true;
    public bool SkipBackgrounds { get; set; } = true;
    public bool Deduplicate { get; set; } = true;
    public bool ConvertEmfToPng { get; set; }
    public bool AutoOpenFolder { get; set; }
    public bool ContextMenuEnabled { get; set; }
    public bool ContextMenuDirectExtract { get; set; }
    public string Language { get; set; } = "auto"; // "auto", "tr", "en"
}

[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AppSettingsJsonContext : JsonSerializerContext;

public static class SettingsService
{
    private static readonly string SettingsDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Prybin");

    private static readonly string SettingsPath = Path.Combine(SettingsDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
            {
                return new AppSettings();
            }

            var json = File.ReadAllText(SettingsPath);
            return JsonSerializer.Deserialize(json, AppSettingsJsonContext.Default.AppSettings) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(SettingsDir);
            var json = JsonSerializer.Serialize(settings, AppSettingsJsonContext.Default.AppSettings);
            var tmpPath = SettingsPath + ".tmp";
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, SettingsPath, overwrite: true);
        }
        catch
        {
            // Ignore settings write failure
        }
    }
}
