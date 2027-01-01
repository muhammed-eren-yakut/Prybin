namespace Prybin.Core.Models;

public sealed class MediaItem
{
    public required string Id { get; init; }
    public required string SourceDocumentPath { get; init; }
    public required string SourceKey { get; init; }
    public required string OriginalName { get; init; }
    public required string Extension { get; init; }
    public required MediaKind Kind { get; init; }
    public long SizeBytes { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public string Sha256Hash { get; set; } = string.Empty;
    public bool IsDuplicate { get; set; }
    public bool IsSmallIcon { get; set; }
    public bool IsLikelyBackground { get; set; }
    public double PageCoverageRatio { get; init; }
    public bool IsVectorFormat { get; init; }
    public bool IsSelected { get; set; } = true;
    public string? PreviewImagePath { get; set; }

    /// <summary>
    /// Internal extractor-specific payload reference (e.g., ZIP entry full name or PDF coordinates).
    /// </summary>
    public object? ExtractorTag { get; init; }
}
