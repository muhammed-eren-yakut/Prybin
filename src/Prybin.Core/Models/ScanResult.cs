namespace Prybin.Core.Models;

public sealed class ScanResult
{
    public IReadOnlyList<MediaItem> Items { get; init; } = [];
    public IReadOnlyList<DocumentWarning> Warnings { get; init; } = [];
    public int ScannedFileCount { get; init; }
}

public sealed class ExtractionResult
{
    public required string OutputDirectory { get; init; }
    public int ExtractedCount { get; init; }
    public long TotalBytesWritten { get; init; }
    public IReadOnlyList<string> OutputFiles { get; init; } = [];
    public IReadOnlyList<DocumentWarning> Warnings { get; init; } = [];
}
