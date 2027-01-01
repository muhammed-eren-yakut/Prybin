using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Prybin.App.Services;
using Prybin.Core.Models;
using Prybin.Core.Security;
using Prybin.Core.Services;

namespace Prybin.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private const int MaxDroppedFiles = 500;

    private readonly ExtractionCoordinator _coordinator = new();
    private readonly AppSettings _settings;
    private readonly List<MediaItem> _allScannedItems = [];
    private CancellationTokenSource? _cts;
    private CancellationTokenSource? _previewCts;
    private bool _suppressSelectionCallback;

    public event Action? TraySettingsChanged;

    public LocalizedStrings Loc { get; } = new();

    public MainViewModel()
    {
        _settings = SettingsService.Load();
        LocalizationService.SetLanguage(_settings.Language);

        _isTopmost = _settings.IsTopmost;
        _minimizeToTray = _settings.MinimizeToTray;
        _startWithWindows = StartupService.IsEnabled();
        _selectedTheme = _settings.Theme;
        _selectedSmallIconPreset = _settings.SmallIconPreset;
        _useFixedOutputDirectory = _settings.UseFixedOutputDirectory;
        _fixedOutputDirectory = _settings.FixedOutputDirectory;
        _skipSmallIcons = _settings.SkipSmallIcons;
        _skipBackgrounds = _settings.SkipBackgrounds;
        _deduplicate = _settings.Deduplicate;
        _convertEmfToPng = _settings.ConvertEmfToPng;
        _autoOpenFolder = _settings.AutoOpenFolder;
        _contextMenuEnabled = ContextMenuService.IsRegistered();
        _contextMenuDirectExtract = _settings.ContextMenuDirectExtract;
        _selectedLanguage = _settings.Language;
    }

    public ObservableCollection<MediaItemViewModel> VisibleItems { get; } = [];
    public ObservableCollection<string> Warnings { get; } = [];

    [ObservableProperty] private bool _hasScanned;
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ExtractSelectedCommand))]
    private bool _isBusy;
    [ObservableProperty] private bool _isSettingsOpen;
    [ObservableProperty] private bool _isDone;
    [ObservableProperty] private bool _isDragOver;
    [ObservableProperty] private bool _isTopmost;
    [ObservableProperty] private bool _minimizeToTray;
    [ObservableProperty] private bool _startWithWindows;
    [ObservableProperty] private string _selectedTheme = "system";
    [ObservableProperty] private string _selectedSmallIconPreset = "5kb_50px";
    [ObservableProperty] private bool _useFixedOutputDirectory;
    [ObservableProperty] private string _fixedOutputDirectory = string.Empty;
    [ObservableProperty] private bool _skipSmallIcons;
    [ObservableProperty] private bool _skipBackgrounds;
    [ObservableProperty] private bool _deduplicate;
    [ObservableProperty] private bool _convertEmfToPng;
    [ObservableProperty] private bool _autoOpenFolder;
    [ObservableProperty] private bool _contextMenuEnabled;
    [ObservableProperty] private bool _contextMenuDirectExtract;
    [ObservableProperty] private string _selectedLanguage = "auto";
    [ObservableProperty] private string _selectedKindFilter = "All";
    [ObservableProperty] private bool _hasMultipleKinds;
    [ObservableProperty] private bool _hasImages;
    [ObservableProperty] private bool _hasAudio;
    [ObservableProperty] private bool _hasVideo;
    [ObservableProperty] private bool _hasAttachments;
    [ObservableProperty] private double _progressValue;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private string _summaryText = string.Empty;
    [ObservableProperty] private string _selectedSummaryText = string.Empty;
    [ObservableProperty] private string _outputDirectory = string.Empty;
    [ObservableProperty] private string _lastExtractedDirectory = string.Empty;
    [ObservableProperty] private MediaItemViewModel? _previewingItem;
    [ObservableProperty] private BitmapImage? _previewImageSource;

    public bool IsPreviewOpen => PreviewingItem is not null;

    public string SkipSmallIconsLabel
    {
        get
        {
            var threshold = SelectedSmallIconPreset switch
            {
                "2kb_32px" => "<2 KB / <32px",
                "15kb_100px" => "<15 KB / <100px",
                "50kb_150px" => "<50 KB / <150px",
                _ => "<5 KB / <50px"
            };
            return string.Format(LocalizationService.Get("SkipSmallIconsFormat"), threshold);
        }
    }

    partial void OnPreviewingItemChanged(MediaItemViewModel? value) => OnPropertyChanged(nameof(IsPreviewOpen));

    partial void OnIsTopmostChanged(bool value) => SaveSettings();

    partial void OnMinimizeToTrayChanged(bool value)
    {
        SaveSettings();
        TraySettingsChanged?.Invoke();
    }

    partial void OnStartWithWindowsChanged(bool value)
    {
        SaveSettings();
        StartupService.SetEnabled(value);
    }

    partial void OnSelectedThemeChanged(string value)
    {
        SaveSettings();
        App.ApplyTheme(value);
    }

    partial void OnSelectedSmallIconPresetChanged(string value)
    {
        SaveSettings();
        OnPropertyChanged(nameof(SkipSmallIconsLabel));
        RefreshFilterView();
    }

    partial void OnUseFixedOutputDirectoryChanged(bool value) => SaveSettings();
    partial void OnFixedOutputDirectoryChanged(string value) => SaveSettings();
    partial void OnSkipSmallIconsChanged(bool value) { SaveSettings(); RefreshFilterView(); }
    partial void OnSkipBackgroundsChanged(bool value) { SaveSettings(); RefreshFilterView(); }
    partial void OnDeduplicateChanged(bool value) { SaveSettings(); RefreshFilterView(); }
    partial void OnSelectedKindFilterChanged(string value) => RebuildVisibleItems();
    partial void OnConvertEmfToPngChanged(bool value) => SaveSettings();
    partial void OnAutoOpenFolderChanged(bool value) => SaveSettings();

    partial void OnContextMenuEnabledChanged(bool value)
    {
        SaveSettings();
        ContextMenuService.SetRegistered(value, ContextMenuDirectExtract, LocalizationService.Get("ContextMenuLabel"));
    }

    partial void OnContextMenuDirectExtractChanged(bool value)
    {
        SaveSettings();
        if (ContextMenuEnabled)
        {
            ContextMenuService.SetRegistered(true, value, LocalizationService.Get("ContextMenuLabel"));
        }
    }

    partial void OnSelectedLanguageChanged(string value)
    {
        SaveSettings();
        LocalizationService.SetLanguage(value);
        if (ContextMenuEnabled)
        {
            ContextMenuService.SetRegistered(true, ContextMenuDirectExtract, LocalizationService.Get("ContextMenuLabel"));
        }

        TraySettingsChanged?.Invoke();
        Loc.Refresh();
        OnPropertyChanged(nameof(SkipSmallIconsLabel));
        UpdateSummaryText();
        UpdateSelectedSummary();
    }

    public ExtractionOptions BuildOptions()
    {
        var (minBytes, minPx) = SelectedSmallIconPreset switch
        {
            "2kb_32px" => (2L * 1024, 32),
            "15kb_100px" => (15L * 1024, 100),
            "50kb_150px" => (50L * 1024, 150),
            _ => (5L * 1024, 50)
        };

        return new ExtractionOptions
        {
            SkipSmallIcons = SkipSmallIcons,
            MinSizeBytes = minBytes,
            MinWidthPx = minPx,
            MinHeightPx = minPx,
            SkipBackgrounds = SkipBackgrounds,
            Deduplicate = Deduplicate,
            ConvertEmfToPng = ConvertEmfToPng,
            AutoOpenFolder = AutoOpenFolder
        };
    }

    public void ReportExternalError(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            Warnings.Add(message);
        }
    }

    public async Task ScanFilesAsync(IReadOnlyList<string> droppedPaths, bool extractImmediately = false)
    {
        var supported = ExpandDroppedPaths(droppedPaths);
        Warnings.Clear();

        if (supported.Count == 0)
        {
            Warnings.Add(Loc.UnsupportedFilesOnly);
            return;
        }

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        _coordinator.ClearTemporaryPreviews();
        IsBusy = true;
        IsDone = false;
        HasScanned = true;
        ClosePreview();
        SelectedKindFilter = "All";
        ProgressValue = 0;
        StatusText = LocalizationService.Get("Scanning");
        _allScannedItems.Clear();
        VisibleItems.Clear();

        OutputDirectory = UseFixedOutputDirectory && !string.IsNullOrWhiteSpace(FixedOutputDirectory)
            ? FixedOutputDirectory
            : SecurityGuard.BuildSafeOutputDirectory(supported[0]);

        var shouldExtractNow = false;
        try
        {
            var progress = new Progress<ScanProgress>(p =>
            {
                if (p.TotalFiles > 0)
                {
                    ProgressValue = (double)p.ProcessedFiles / p.TotalFiles * 100.0;
                }
                StatusText = string.IsNullOrEmpty(p.CurrentFile)
                    ? LocalizationService.Get("Scanning")
                    : $"{LocalizationService.Get("Scanning")} {p.CurrentFile}";
            });

            var result = await _coordinator.ScanFilesAsync(supported, BuildOptions(), progress, _cts.Token);
            _allScannedItems.AddRange(result.Items);

            foreach (var warning in result.Warnings)
            {
                Warnings.Add(FormatWarning(warning));
            }

            RefreshFilterView();
            shouldExtractNow = extractImmediately && VisibleItems.Any(v => v.IsSelected);
        }
        catch (OperationCanceledException)
        {
            StatusText = string.Empty;
        }
        catch (Exception ex)
        {
            Warnings.Add(ex.Message);
        }
        finally
        {
            IsBusy = false;
            ProgressValue = 0;
        }

        if (shouldExtractNow)
        {
            await ExtractSelectedAsync();
        }
    }

    private List<string> ExpandDroppedPaths(IReadOnlyList<string> paths)
    {
        var collected = new List<string>();
        var enumOpts = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = true
        };

        foreach (var path in paths)
        {
            if (collected.Count >= MaxDroppedFiles)
            {
                break;
            }

            if (File.Exists(path))
            {
                if (_coordinator.IsSupportedFile(path))
                {
                    collected.Add(path);
                }
            }
            else if (Directory.Exists(path))
            {
                try
                {
                    foreach (var file in Directory.EnumerateFiles(path, "*.*", enumOpts))
                    {
                        if (collected.Count >= MaxDroppedFiles)
                        {
                            break;
                        }

                        if (_coordinator.IsSupportedFile(file))
                        {
                            collected.Add(file);
                        }
                    }
                }
                catch
                {
                    // Ignore inaccessible directories
                }
            }
        }

        return collected.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    private bool CanExtract() => !IsBusy && VisibleItems.Any(v => v.IsSelected);

    [RelayCommand(CanExecute = nameof(CanExtract))]
    private async Task ExtractSelectedAsync()
    {
        if (IsBusy || string.IsNullOrWhiteSpace(OutputDirectory))
        {
            return;
        }

        var selectedModels = VisibleItems.Where(v => v.IsSelected).Select(v => v.Model).ToList();
        if (selectedModels.Count == 0)
        {
            return;
        }

        _cts?.Cancel();
        _cts?.Dispose();
        _cts = new CancellationTokenSource();

        IsBusy = true;
        IsDone = false;
        ProgressValue = 0;

        try
        {
            var progress = new Progress<(int Done, int Total, string CurrentName)>(p =>
            {
                ProgressValue = p.Total > 0 ? (double)p.Done / p.Total * 100.0 : 0;
                StatusText = $"{LocalizationService.Get("Extracting")} {p.CurrentName} ({p.Done}/{p.Total})";
            });

            var result = await _coordinator.ExtractSelectedAsync(selectedModels, OutputDirectory, BuildOptions(), progress, _cts.Token);
            foreach (var warning in result.Warnings)
            {
                Warnings.Add(FormatWarning(warning));
            }

            LastExtractedDirectory = result.OutputDirectory;
            IsDone = result.ExtractedCount > 0;
            StatusText = string.Format(
                LocalizationService.Get("DoneMessage"),
                result.ExtractedCount,
                MediaItemViewModel.FormatBytes(result.TotalBytesWritten));

            if (AutoOpenFolder && result.ExtractedCount > 0)
            {
                OpenOutputFolder();
            }
        }
        catch (OperationCanceledException)
        {
            StatusText = string.Empty;
        }
        catch (Exception ex)
        {
            Warnings.Add($"{Loc.ExtractionErrorPrefix}: {ex.Message}");
        }
        finally
        {
            IsBusy = false;
            ProgressValue = 0;
        }
    }

    [RelayCommand]
    private void SetKindFilter(string kind) => SelectedKindFilter = kind;

    [RelayCommand]
    private async Task OpenPreviewAsync(MediaItemViewModel? item)
    {
        if (item is null || !item.HasPreview)
        {
            return;
        }

        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _previewCts = new CancellationTokenSource();
        var token = _previewCts.Token;

        PreviewingItem = item;
        PreviewImageSource = BitmapHelper.LoadFromFile(item.PreviewPath);

        try
        {
            var bytes = await _coordinator.LoadPreviewBytesAsync(item.Model, token);
            if (bytes is { Length: > 0 } && !token.IsCancellationRequested && ReferenceEquals(PreviewingItem, item))
            {
                PreviewImageSource = BitmapHelper.LoadFromBytes(bytes, decodePixelWidth: 1200);
            }
        }
        catch (OperationCanceledException)
        {
            // Ignore cancelled preview load
        }
        catch
        {
            // Fallback thumbnail already displayed
        }
    }

    [RelayCommand]
    private void ClosePreview()
    {
        _previewCts?.Cancel();
        PreviewingItem = null;
        PreviewImageSource = null;
    }

    [RelayCommand]
    private void CancelOperation() => _cts?.Cancel();

    [RelayCommand]
    private void ToggleSettings() => IsSettingsOpen = !IsSettingsOpen;

    [RelayCommand]
    private void CloseSettings() => IsSettingsOpen = false;

    [RelayCommand]
    private void OpenOutputFolder()
    {
        var dir = Directory.Exists(LastExtractedDirectory) ? LastExtractedDirectory : OutputDirectory;
        if (string.IsNullOrWhiteSpace(dir))
        {
            return;
        }

        var fullPath = Path.GetFullPath(dir);
        if (!Directory.Exists(fullPath))
        {
            return;
        }

        var psi = new ProcessStartInfo("explorer.exe") { UseShellExecute = false };
        psi.ArgumentList.Add(fullPath);
        Process.Start(psi);
    }

    [RelayCommand]
    private void ResetToDropzone()
    {
        _cts?.Cancel();
        _coordinator.ClearTemporaryPreviews();
        HasScanned = false;
        IsDone = false;
        ClosePreview();
        StatusText = string.Empty;
        SummaryText = string.Empty;
        SelectedSummaryText = string.Empty;
        Warnings.Clear();
        _allScannedItems.Clear();
        VisibleItems.Clear();
        ExtractSelectedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private void SelectAll()
    {
        _suppressSelectionCallback = true;
        try
        {
            foreach (var item in VisibleItems)
            {
                item.IsSelected = true;
            }
        }
        finally
        {
            _suppressSelectionCallback = false;
        }
        UpdateSelectedSummary();
    }

    [RelayCommand]
    private void SelectNone()
    {
        _suppressSelectionCallback = true;
        try
        {
            foreach (var item in VisibleItems)
            {
                item.IsSelected = false;
            }
        }
        finally
        {
            _suppressSelectionCallback = false;
        }
        UpdateSelectedSummary();
    }

    private void RefreshFilterView()
    {
        var options = BuildOptions();
        MediaFilterService.ApplyFilters(_allScannedItems, options);
        RebuildVisibleItems();
    }

    private void RebuildVisibleItems()
    {
        var options = BuildOptions();
        var baseVisible = MediaFilterService.GetVisibleItems(_allScannedItems, options);

        HasImages = baseVisible.Any(i => i.Kind is MediaKind.Image or MediaKind.Vector);
        HasAudio = baseVisible.Any(i => i.Kind == MediaKind.Audio);
        HasVideo = baseVisible.Any(i => i.Kind == MediaKind.Video);
        HasAttachments = baseVisible.Any(i => i.Kind == MediaKind.Attachment);
        var kindCount = (HasImages ? 1 : 0) + (HasAudio ? 1 : 0) + (HasVideo ? 1 : 0) + (HasAttachments ? 1 : 0);
        HasMultipleKinds = kindCount > 1;

        var filtered = SelectedKindFilter switch
        {
            "Image" => baseVisible.Where(i => i.Kind is MediaKind.Image or MediaKind.Vector),
            "Audio" => baseVisible.Where(i => i.Kind == MediaKind.Audio),
            "Video" => baseVisible.Where(i => i.Kind == MediaKind.Video),
            "Attachment" => baseVisible.Where(i => i.Kind == MediaKind.Attachment),
            _ => baseVisible
        };

        VisibleItems.Clear();
        foreach (var item in filtered)
        {
            VisibleItems.Add(new MediaItemViewModel(item, UpdateSelectedSummary));
        }

        UpdateSummaryText();
        UpdateSelectedSummary();
    }

    private void UpdateSelectedSummary()
    {
        if (_suppressSelectionCallback)
        {
            return;
        }

        var selectedCount = VisibleItems.Count(v => v.IsSelected);
        var selectedBytes = VisibleItems.Where(v => v.IsSelected).Sum(v => v.Model.SizeBytes);
        SelectedSummaryText = VisibleItems.Count > 0
            ? string.Format(LocalizationService.Get("SelectedCounter"), selectedCount, VisibleItems.Count, MediaItemViewModel.FormatBytes(selectedBytes))
            : string.Empty;
        ExtractSelectedCommand.NotifyCanExecuteChanged();
    }

    private void UpdateSummaryText()
    {
        if (VisibleItems.Count == 0)
        {
            SummaryText = HasScanned ? LocalizationService.Get("NoMediaFound") : string.Empty;
            return;
        }

        var parts = new List<string>();
        var images = VisibleItems.Where(v => v.Model.Kind is MediaKind.Image or MediaKind.Vector).ToList();
        if (images.Count > 0)
        {
            var byExt = images
                .GroupBy(i => i.ExtensionBadge)
                .OrderByDescending(g => g.Count())
                .Select(g => $"{g.Count()} {g.Key}");
            parts.Add($"{images.Count} {LocalizationService.Get("ImageWord")} ({string.Join(", ", byExt)})");
        }

        var audioCount = VisibleItems.Count(v => v.Model.Kind == MediaKind.Audio);
        if (audioCount > 0) parts.Add($"{audioCount} {LocalizationService.Get("AudioWord")}");

        var videoCount = VisibleItems.Count(v => v.Model.Kind == MediaKind.Video);
        if (videoCount > 0) parts.Add($"{videoCount} {LocalizationService.Get("VideoWord")}");

        var attachCount = VisibleItems.Count(v => v.Model.Kind == MediaKind.Attachment);
        if (attachCount > 0) parts.Add($"{attachCount} {LocalizationService.Get("AttachmentWord")}");

        var totalBytes = VisibleItems.Sum(v => v.Model.SizeBytes);
        parts.Add($"{LocalizationService.Get("TotalWord")} {MediaItemViewModel.FormatBytes(totalBytes)}");

        SummaryText = string.Join(" • ", parts);
    }

    private static string FormatWarning(DocumentWarning warning)
    {
        var localized = warning.Kind switch
        {
            DocumentWarningKind.Encrypted => LocalizationService.Get("WarnEncrypted"),
            DocumentWarningKind.Corrupted => LocalizationService.Get("WarnCorrupted"),
            DocumentWarningKind.UnsupportedFormat => LocalizationService.Get("WarnUnsupported"),
            DocumentWarningKind.ZipBombSuspected => LocalizationService.Get("WarnZipBomb"),
            DocumentWarningKind.ReadError => LocalizationService.Get("WarnReadError"),
            _ => warning.Message
        };
        return $"{Path.GetFileName(warning.FilePath)}: {localized}";
    }

    private void SaveSettings()
    {
        _settings.IsTopmost = IsTopmost;
        _settings.MinimizeToTray = MinimizeToTray;
        _settings.StartWithWindows = StartWithWindows;
        _settings.Theme = SelectedTheme;
        _settings.SmallIconPreset = SelectedSmallIconPreset;
        _settings.UseFixedOutputDirectory = UseFixedOutputDirectory;
        _settings.FixedOutputDirectory = FixedOutputDirectory;
        _settings.SkipSmallIcons = SkipSmallIcons;
        _settings.SkipBackgrounds = SkipBackgrounds;
        _settings.Deduplicate = Deduplicate;
        _settings.ConvertEmfToPng = ConvertEmfToPng;
        _settings.AutoOpenFolder = AutoOpenFolder;
        _settings.ContextMenuEnabled = ContextMenuEnabled;
        _settings.ContextMenuDirectExtract = ContextMenuDirectExtract;
        _settings.Language = SelectedLanguage;
        SettingsService.Save(_settings);
    }

    public void Dispose()
    {
        _previewCts?.Cancel();
        _previewCts?.Dispose();
        _cts?.Cancel();
        _cts?.Dispose();
        _coordinator.Dispose();
    }
}
