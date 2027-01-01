namespace Prybin.Core.Models;

public sealed record ExtractionOptions
{
    public bool SkipSmallIcons { get; init; } = true;
    public long MinSizeBytes { get; init; } = 5 * 1024;
    public int MinWidthPx { get; init; } = 50;
    public int MinHeightPx { get; init; } = 50;
    public bool SkipBackgrounds { get; init; } = true;
    public bool Deduplicate { get; init; } = true;
    public bool ConvertEmfToPng { get; init; } = false;
    public string OutputFolderSuffix { get; init; } = "_prybin";
    public bool AutoOpenFolder { get; init; } = false;
}
