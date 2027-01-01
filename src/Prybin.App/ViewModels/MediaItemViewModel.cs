using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Prybin.Core.Models;

namespace Prybin.App.ViewModels;

public sealed partial class MediaItemViewModel : ObservableObject
{
    private readonly Action? _onSelectionChanged;

    public MediaItem Model { get; }

    public MediaItemViewModel(MediaItem model, Action? onSelectionChanged = null)
    {
        Model = model;
        _onSelectionChanged = onSelectionChanged;
        _isSelected = model.IsSelected;
    }

    [ObservableProperty]
    private bool _isSelected;

    partial void OnIsSelectedChanged(bool value)
    {
        Model.IsSelected = value;
        _onSelectionChanged?.Invoke();
    }

    [RelayCommand]
    private void ToggleSelection()
    {
        IsSelected = !IsSelected;
    }

    public string Name => Model.OriginalName;
    public string ExtensionBadge => Model.Extension.TrimStart('.').ToUpperInvariant();
    public bool IsVectorFormat => Model.IsVectorFormat;
    public bool IsLikelyBackground => Model.IsLikelyBackground;
    public bool HasPreview => !string.IsNullOrEmpty(Model.PreviewImagePath) && File.Exists(Model.PreviewImagePath);
    public string? PreviewPath => Model.PreviewImagePath;

    public string DimensionsText => Model.Width > 0 && Model.Height > 0
        ? $"{Model.Width}×{Model.Height}"
        : Model.Kind.ToString();

    public string SizeText => FormatBytes(Model.SizeBytes);

    public static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F1} MB";
    }
}
