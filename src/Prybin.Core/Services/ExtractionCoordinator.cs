using Prybin.Core.Extractors;
using Prybin.Core.Models;
using Prybin.Core.Security;

namespace Prybin.Core.Services;

public sealed class ExtractionCoordinator : IDisposable
{
    private readonly IReadOnlyList<IMediaExtractor> _extractors;
    private readonly ThumbnailService _thumbnailService = new();

    public ExtractionCoordinator()
    {
        _extractors =
        [
            new PdfMediaExtractor(),
            new ZipMediaExtractor()
        ];
    }

    public bool IsSupportedFile(string filePath)
        => _extractors.Any(e => e.CanHandle(filePath));

    public async Task<ScanResult> ScanFilesAsync(
        IReadOnlyList<string> filePaths,
        ExtractionOptions options,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        var allItems = new List<MediaItem>();
        var allWarnings = new List<DocumentWarning>();
        var processed = 0;

        foreach (var path in filePaths)
        {
            ct.ThrowIfCancellationRequested();
            processed++;
            progress?.Report(new ScanProgress(Path.GetFileName(path), processed, filePaths.Count, allItems.Count));

            if (!File.Exists(path))
            {
                allWarnings.Add(new DocumentWarning(path, DocumentWarningKind.ReadError, "File not found."));
                continue;
            }

            var extractor = _extractors.FirstOrDefault(e => e.CanHandle(path));
            if (extractor is null)
            {
                allWarnings.Add(new DocumentWarning(path, DocumentWarningKind.UnsupportedFormat, "Unsupported file format."));
                continue;
            }

            var result = await Task.Run(() => extractor.ScanAsync(path, options, _thumbnailService, ct), ct).ConfigureAwait(false);
            allItems.AddRange(result.Items);
            allWarnings.AddRange(result.Warnings);
        }

        MediaFilterService.ApplyFilters(allItems, options);
        progress?.Report(new ScanProgress(string.Empty, filePaths.Count, filePaths.Count, allItems.Count));

        return new ScanResult
        {
            Items = allItems,
            Warnings = allWarnings,
            ScannedFileCount = filePaths.Count
        };
    }

    public async Task<ExtractionResult> ExtractSelectedAsync(
        IReadOnlyList<MediaItem> items,
        string outputDirectory,
        ExtractionOptions options,
        IProgress<(int Done, int Total, string CurrentName)>? progress = null,
        CancellationToken ct = default)
    {
        var selected = items.Where(i => i.IsSelected).ToList();
        Directory.CreateDirectory(outputDirectory);

        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var existingFile in Directory.EnumerateFiles(outputDirectory))
        {
            usedNames.Add(Path.GetFileName(existingFile));
        }
        var outputFiles = new List<string>(selected.Count);
        var warnings = new List<DocumentWarning>();
        long totalBytes = 0;
        var doneCount = 0;

        foreach (var group in selected.GroupBy(i => i.SourceDocumentPath, StringComparer.OrdinalIgnoreCase))
        {
            ct.ThrowIfCancellationRequested();
            var extractor = _extractors.FirstOrDefault(e => e.CanHandle(group.Key));
            if (extractor is null)
            {
                continue;
            }

            var batch = new List<(MediaItem Item, Func<Stream> OpenDestination)>();
            var plannedPaths = new List<string>();
            foreach (var item in group)
            {
                var targetName = item.OriginalName;
                if (item.IsVectorFormat && options.ConvertEmfToPng)
                {
                    targetName = Path.ChangeExtension(targetName, ".png");
                }

                var uniquePath = SecurityGuard.ResolveUniquePath(outputDirectory, targetName, usedNames);
                plannedPaths.Add(uniquePath);

                batch.Add((item, () =>
                {
                    doneCount++;
                    progress?.Report((doneCount, selected.Count, Path.GetFileName(uniquePath)));
                    return new FileStream(uniquePath, FileMode.Create, FileAccess.Write, FileShare.None, 64 * 1024, useAsync: true);
                }));
            }

            try
            {
                var batchResults = await Task.Run(
                    () => extractor.ExtractBatchAsync(group.Key, batch, options, ct),
                    ct).ConfigureAwait(false);

                for (var idx = 0; idx < batchResults.Count; idx++)
                {
                    totalBytes += batchResults[idx].BytesWritten;
                    if (idx < plannedPaths.Count && File.Exists(plannedPaths[idx]))
                    {
                        outputFiles.Add(plannedPaths[idx]);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                warnings.Add(new DocumentWarning(group.Key, DocumentWarningKind.ReadError, ex.Message));
            }
        }

        return new ExtractionResult
        {
            OutputDirectory = outputDirectory,
            ExtractedCount = outputFiles.Count,
            TotalBytesWritten = totalBytes,
            OutputFiles = outputFiles,
            Warnings = warnings
        };
    }

    public static void ShutdownPdfium() => PdfiumNative.Shutdown();

    public void ClearTemporaryPreviews() => _thumbnailService.ClearSessionFiles();

    public async Task<byte[]?> LoadPreviewBytesAsync(MediaItem item, CancellationToken ct = default)
    {
        if (item.Kind is not (MediaKind.Image or MediaKind.Vector))
        {
            return null;
        }

        var extractor = _extractors.FirstOrDefault(e => e.CanHandle(item.SourceDocumentPath));
        if (extractor is null)
        {
            return null;
        }

        using var ms = new MemoryStream();
        var previewOptions = new ExtractionOptions { ConvertEmfToPng = true };
        await Task.Run(() => extractor.ExtractItemAsync(item, ms, previewOptions, ct), ct).ConfigureAwait(false);
        return ms.ToArray();
    }

    public void Dispose()
    {
        _thumbnailService.Dispose();
    }
}
