using CommunityToolkit.Mvvm.ComponentModel;
using Prybin.App.Services;

namespace Prybin.App.ViewModels;

public sealed class LocalizedStrings : ObservableObject
{
    public string AppTitle => LocalizationService.Get("AppTitle");
    public string AppSubtitle => LocalizationService.Get("AppSubtitle");
    public string DropTitle => LocalizationService.Get("DropTitle");
    public string DropHint => LocalizationService.Get("DropHint");
    public string BrowseFiles => LocalizationService.Get("BrowseFiles");
    public string AlwaysOnTop => LocalizationService.Get("AlwaysOnTop");
    public string Settings => LocalizationService.Get("Settings");
    public string Cancel => LocalizationService.Get("Cancel");
    public string SkipSmallIcons => LocalizationService.Get("SkipSmallIcons");
    public string SkipBackgrounds => LocalizationService.Get("SkipBackgrounds");
    public string Deduplicate => LocalizationService.Get("Deduplicate");
    public string ConvertEmf => LocalizationService.Get("ConvertEmf");
    public string AutoOpenFolder => LocalizationService.Get("AutoOpenFolder");
    public string ContextMenuEnable => LocalizationService.Get("ContextMenuEnable");
    public string ContextMenuDirect => LocalizationService.Get("ContextMenuDirect");
    public string ExtractButton => LocalizationService.Get("ExtractButton");
    public string OpenFolderButton => LocalizationService.Get("OpenFolderButton");
    public string ClearButton => LocalizationService.Get("ClearButton");
    public string ChangeFolder => LocalizationService.Get("ChangeFolder");
    public string OutputFolderLabel => LocalizationService.Get("OutputFolderLabel");
    public string ZeroNetworkBadge => LocalizationService.Get("ZeroNetworkBadge");
    public string LanguageLabel => LocalizationService.Get("LanguageLabel");
    public string SelectAll => LocalizationService.Get("SelectAll");
    public string SelectNone => LocalizationService.Get("SelectNone");
    public string FilterAll => LocalizationService.Get("FilterAll");
    public string FilterImages => LocalizationService.Get("FilterImages");
    public string FilterAudio => LocalizationService.Get("FilterAudio");
    public string FilterVideo => LocalizationService.Get("FilterVideo");
    public string FilterAttachments => LocalizationService.Get("FilterAttachments");
    public string PreviewTooltip => LocalizationService.Get("PreviewTooltip");
    public string ClosePreview => LocalizationService.Get("ClosePreview");
    public string BackgroundBadge => LocalizationService.Get("BackgroundBadge");
    public string SettingsGeneralSection => LocalizationService.Get("SettingsGeneralSection");
    public string SettingsSystemSection => LocalizationService.Get("SettingsSystemSection");
    public string SettingsExtractionSection => LocalizationService.Get("SettingsExtractionSection");
    public string ThemeLabel => LocalizationService.Get("ThemeLabel");
    public string ThemeSystem => LocalizationService.Get("ThemeSystem");
    public string ThemeDark => LocalizationService.Get("ThemeDark");
    public string ThemeLight => LocalizationService.Get("ThemeLight");
    public string MinimizeToTrayText => LocalizationService.Get("MinimizeToTrayText");
    public string StartWithWindowsText => LocalizationService.Get("StartWithWindowsText");
    public string SmallIconThresholdLabel => LocalizationService.Get("SmallIconThresholdLabel");
    public string OutputModeLabel => LocalizationService.Get("OutputModeLabel");
    public string OutputModeBesideSource => LocalizationService.Get("OutputModeBesideSource");
    public string OutputModeFixed => LocalizationService.Get("OutputModeFixed");
    public string CloseSettings => LocalizationService.Get("CloseSettings");
    public string UnsupportedFilesOnly => LocalizationService.Get("UnsupportedFilesOnly");
    public string ExtractionErrorPrefix => LocalizationService.Get("ExtractionErrorPrefix");

    public void Refresh() => OnPropertyChanged(string.Empty);
}
