using Prybin.Core.Models;
using Prybin.Core.Services;

namespace Prybin.Core.Extractors;

public interface IMediaExtractor
{
    bool CanHandle(string filePath);

    Task<ScanResult> ScanAsync(
        string filePath,
        ExtractionOptions options,
        ThumbnailService thumbnailService,
        CancellationToken ct = default);

    Task<long> ExtractItemAsync(
        MediaItem item,
        Stream destination,
        ExtractionOptions options,
        CancellationToken ct = default);

    async Task<IReadOnlyList<(MediaItem Item, long BytesWritten)>> ExtractBatchAsync(
        string sourceDocumentPath,
        IReadOnlyList<(MediaItem Item, Func<Stream> OpenDestination)> batch,
        ExtractionOptions options,
        CancellationToken ct = default)
    {
        var results = new List<(MediaItem, long)>(batch.Count);
        foreach (var (item, openDest) in batch)
        {
            ct.ThrowIfCancellationRequested();
            await using var dest = openDest();
            var bytes = await ExtractItemAsync(item, dest, options, ct).ConfigureAwait(false);
            results.Add((item, bytes));
        }

        return results;
    }
}
