using System.IO.Compression;
using System.Xml.Linq;
using Prybin.Core.Models;
using Prybin.Core.Security;
using Prybin.Core.Services;

namespace Prybin.Core.Extractors;

public sealed class ZipMediaExtractor : IMediaExtractor
{
    private static readonly HashSet<string> SupportedArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".docx", ".pptx", ".xlsx", ".epub", ".odt", ".odp", ".ods"
    };

    private static readonly Dictionary<string, MediaKind> MediaExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = MediaKind.Image,
        [".jpg"] = MediaKind.Image,
        [".jpeg"] = MediaKind.Image,
        [".webp"] = MediaKind.Image,
        [".gif"] = MediaKind.Image,
        [".bmp"] = MediaKind.Image,
        [".tif"] = MediaKind.Image,
        [".tiff"] = MediaKind.Image,
        [".svg"] = MediaKind.Vector,
        [".emf"] = MediaKind.Vector,
        [".wmf"] = MediaKind.Vector,
        [".mp3"] = MediaKind.Audio,
        [".wav"] = MediaKind.Audio,
        [".m4a"] = MediaKind.Audio,
        [".ogg"] = MediaKind.Audio,
        [".flac"] = MediaKind.Audio,
        [".mp4"] = MediaKind.Video,
        [".webm"] = MediaKind.Video,
        [".mov"] = MediaKind.Video,
        [".avi"] = MediaKind.Video
    };

    public bool CanHandle(string filePath)
    {
        var ext = Path.GetExtension(filePath);
        return SupportedArchiveExtensions.Contains(ext);
    }

    public async Task<ScanResult> ScanAsync(
        string filePath,
        ExtractionOptions options,
        ThumbnailService thumbnailService,
        CancellationToken ct = default)
    {
        var items = new List<MediaItem>();
        var warnings = new List<DocumentWarning>();

        try
        {
            using var archive = ZipFile.OpenRead(filePath);
            var docExt = Path.GetExtension(filePath);
            var bgTargets = docExt.Equals(".pptx", StringComparison.OrdinalIgnoreCase) ||
                            docExt.Equals(".odp", StringComparison.OrdinalIgnoreCase)
                ? CollectPresentationBackgroundTargets(archive, docExt)
                : [];
            long cumulativeBytes = 0;
            var entryIndex = 0;

            foreach (var entry in archive.Entries)
            {
                ct.ThrowIfCancellationRequested();
                entryIndex++;

                if (string.IsNullOrEmpty(entry.Name))
                {
                    continue; // Directory entry
                }

                var ext = Path.GetExtension(entry.Name);
                if (!MediaExtensions.TryGetValue(ext, out var kind))
                {
                    continue;
                }

                if (!SecurityGuard.IsZipEntrySafe(entry.CompressedLength, entry.Length, entryIndex, cumulativeBytes, out var reason))
                {
                    warnings.Add(new DocumentWarning(filePath, DocumentWarningKind.ZipBombSuspected, reason ?? "Zip safety limit exceeded."));
                    break;
                }

                await using var entryStream = entry.Open();
                using var buffer = new MemoryStream();
                var copySuccess = await CopyBoundedAsync(entryStream, buffer, entry.CompressedLength, cumulativeBytes, ct).ConfigureAwait(false);
                if (!copySuccess.IsSafe)
                {
                    warnings.Add(new DocumentWarning(filePath, DocumentWarningKind.ZipBombSuspected, copySuccess.Reason ?? "Zip Bomb detected while streaming."));
                    break;
                }

                cumulativeBytes += buffer.Length;
                buffer.Position = 0;

                if (!MatchesKnownMediaSignatureOrText(buffer, ext))
                {
                    continue;
                }

                buffer.Position = 0;
                var hash = await DeduplicationService.ComputeSha256HexAsync(buffer, ct).ConfigureAwait(false);
                var itemId = Guid.NewGuid().ToString("N");

                string? previewPath = null;
                var width = 0;
                var height = 0;

                if (kind is MediaKind.Image or MediaKind.Vector)
                {
                    buffer.Position = 0;
                    (previewPath, width, height) = thumbnailService.TryCreateThumbnail(buffer, itemId, ext);
                }

                var normalizedExt = ext.ToLowerInvariant();
                var isVector = normalizedExt is ".emf" or ".wmf";
                var normalizedEntryPath = entry.FullName.Replace('\\', '/').TrimStart('/');
                var isBgTarget = bgTargets.Contains(normalizedEntryPath);
                var isLikelyBackground = isBgTarget && kind == MediaKind.Image &&
                    BackgroundDetector.AnalyzeIsLikelyBackground(buffer.ToArray(), 1.0);

                items.Add(new MediaItem
                {
                    Id = itemId,
                    SourceDocumentPath = filePath,
                    SourceKey = entry.FullName,
                    OriginalName = SecurityGuard.SanitizeFileName(entry.Name, "media", normalizedExt),
                    Extension = normalizedExt,
                    Kind = kind,
                    SizeBytes = buffer.Length,
                    Width = width,
                    Height = height,
                    Sha256Hash = hash,
                    IsLikelyBackground = isLikelyBackground,
                    PageCoverageRatio = isBgTarget ? 1.0 : 0.0,
                    IsVectorFormat = isVector,
                    PreviewImagePath = previewPath,
                    ExtractorTag = entry.FullName
                });
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidDataException)
        {
            warnings.Add(new DocumentWarning(filePath, DocumentWarningKind.Corrupted, "Archive is corrupted or invalid."));
        }
        catch (UnauthorizedAccessException)
        {
            warnings.Add(new DocumentWarning(filePath, DocumentWarningKind.Encrypted, "File could not be accessed or is encrypted."));
        }
        catch (Exception ex)
        {
            var kind = ex.Message.Contains("encrypt", StringComparison.OrdinalIgnoreCase) ||
                       ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase)
                ? DocumentWarningKind.Encrypted
                : DocumentWarningKind.ReadError;
            warnings.Add(new DocumentWarning(filePath, kind, ex.Message));
        }

        return new ScanResult
        {
            Items = items,
            Warnings = warnings,
            ScannedFileCount = 1
        };
    }

    public async Task<long> ExtractItemAsync(
        MediaItem item,
        Stream destination,
        ExtractionOptions options,
        CancellationToken ct = default)
    {
        if (item.ExtractorTag is not string entryFullName)
        {
            throw new InvalidOperationException("Missing ZIP entry reference.");
        }

        using var archive = ZipFile.OpenRead(item.SourceDocumentPath);
        var entry = archive.GetEntry(entryFullName)
            ?? throw new FileNotFoundException($"Archive entry '{entryFullName}' not found.");

        await using var entryStream = entry.Open();

        if (item.IsVectorFormat && options.ConvertEmfToPng)
        {
            using var ms = new MemoryStream();
            var copyRes = await CopyBoundedAsync(entryStream, ms, entry.CompressedLength, 0, ct).ConfigureAwait(false);
            if (!copyRes.IsSafe)
            {
                throw new InvalidDataException(copyRes.Reason ?? "Zip safety limit exceeded.");
            }

            ms.Position = 0;
            var pngBytes = EmfConverter.ConvertToPngBytes(ms);
            await destination.WriteAsync(pngBytes, ct).ConfigureAwait(false);
            return pngBytes.LongLength;
        }

        return await CopyBoundedToStreamAsync(entryStream, destination, entry.CompressedLength, ct).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<(MediaItem Item, long BytesWritten)>> ExtractBatchAsync(
        string sourceDocumentPath,
        IReadOnlyList<(MediaItem Item, Func<Stream> OpenDestination)> batch,
        ExtractionOptions options,
        CancellationToken ct = default)
    {
        var results = new List<(MediaItem, long)>(batch.Count);
        using var archive = ZipFile.OpenRead(sourceDocumentPath);
        long cumulativeBytes = 0;

        foreach (var (item, openDest) in batch)
        {
            ct.ThrowIfCancellationRequested();
            if (item.ExtractorTag is not string entryFullName)
            {
                throw new InvalidOperationException("Missing ZIP entry reference.");
            }

            var entry = archive.GetEntry(entryFullName)
                ?? throw new FileNotFoundException($"Archive entry '{entryFullName}' not found.");

            await using var entryStream = entry.Open();
            await using var destination = openDest();

            if (item.IsVectorFormat && options.ConvertEmfToPng)
            {
                using var ms = new MemoryStream();
                var copyRes = await CopyBoundedAsync(entryStream, ms, entry.CompressedLength, cumulativeBytes, ct).ConfigureAwait(false);
                if (!copyRes.IsSafe)
                {
                    throw new InvalidDataException(copyRes.Reason ?? "Zip safety limit exceeded.");
                }

                cumulativeBytes += ms.Length;
                ms.Position = 0;
                var pngBytes = EmfConverter.ConvertToPngBytes(ms);
                await destination.WriteAsync(pngBytes, ct).ConfigureAwait(false);
                results.Add((item, pngBytes.LongLength));
            }
            else
            {
                var written = await CopyBoundedToStreamAsync(entryStream, destination, entry.CompressedLength, ct, cumulativeBytes).ConfigureAwait(false);
                cumulativeBytes += written;
                results.Add((item, written));
            }
        }

        return results;
    }

    private static async Task<long> CopyBoundedToStreamAsync(
        Stream source,
        Stream destination,
        long compressedBytes,
        CancellationToken ct,
        long cumulativeBytes = 0)
    {
        var chunk = new byte[64 * 1024];
        long totalRead = 0;
        int read;
        while ((read = await source.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            totalRead += read;
            if (!SecurityGuard.IsZipEntrySafe(compressedBytes, totalRead, 1, cumulativeBytes, out var reason))
            {
                throw new InvalidDataException(reason ?? "Zip safety limit exceeded.");
            }

            await destination.WriteAsync(chunk.AsMemory(0, read), ct).ConfigureAwait(false);
        }

        return totalRead;
    }

    private static async Task<(bool IsSafe, string? Reason)> CopyBoundedAsync(
        Stream source,
        MemoryStream destination,
        long compressedBytes,
        long cumulativeBytes,
        CancellationToken ct)
    {
        var chunk = new byte[64 * 1024];
        long totalRead = 0;
        int read;
        while ((read = await source.ReadAsync(chunk, ct).ConfigureAwait(false)) > 0)
        {
            totalRead += read;
            if (!SecurityGuard.IsZipEntrySafe(compressedBytes, totalRead, 1, cumulativeBytes, out var reason))
            {
                return (false, reason);
            }

            destination.Write(chunk, 0, read);
        }

        return (true, null);
    }

    private static bool MatchesKnownMediaSignatureOrText(MemoryStream stream, string ext)
    {
        if (stream.Length < 4)
        {
            return false;
        }

        Span<byte> header = stackalloc byte[16];
        var read = stream.Read(header);
        var span = header[..read];

        return ext.ToLowerInvariant() switch
        {
            ".png" => span.Length >= 8 && span[0] == 0x89 && span[1] == 0x50 && span[2] == 0x4E && span[3] == 0x47,
            ".jpg" or ".jpeg" => span.Length >= 3 && span[0] == 0xFF && span[1] == 0xD8 && span[2] == 0xFF,
            ".gif" => span.Length >= 4 && span[0] == 0x47 && span[1] == 0x49 && span[2] == 0x46 && span[3] == 0x38,
            ".bmp" => span.Length >= 2 && span[0] == 0x42 && span[1] == 0x4D,
            ".webp" => span.Length >= 12 && span[0] == 0x52 && span[1] == 0x49 && span[2] == 0x46 && span[3] == 0x46
                       && span[8] == 0x57 && span[9] == 0x45 && span[10] == 0x42 && span[11] == 0x50,
            ".tif" or ".tiff" => (span[0] == 0x49 && span[1] == 0x49 && span[2] == 0x2A && span[3] == 0x00) ||
                                 (span[0] == 0x4D && span[1] == 0x4D && span[2] == 0x00 && span[3] == 0x2A),
            ".emf" => span.Length >= 4 && span[0] == 0x01 && span[1] == 0x00 && span[2] == 0x00 && span[3] == 0x00,
            ".wmf" => (span[0] == 0xD7 && span[1] == 0xCD && span[2] == 0xC6 && span[3] == 0x9A) ||
                      (span[0] == 0x01 && span[1] == 0x00 && span[2] == 0x09 && span[3] == 0x00),
            ".mp3" => (span[0] == 0x49 && span[1] == 0x44 && span[2] == 0x33) ||
                      (span[0] == 0xFF && (span[1] & 0xE0) == 0xE0),
            ".wav" => span.Length >= 12 && span[0] == 0x52 && span[1] == 0x49 && span[2] == 0x46 && span[3] == 0x46
                      && span[8] == 0x57 && span[9] == 0x41 && span[10] == 0x56 && span[11] == 0x45,
            ".ogg" => span[0] == 0x4F && span[1] == 0x67 && span[2] == 0x67 && span[3] == 0x53,
            ".mp4" or ".m4a" or ".mov" => span.Length >= 8 && span[4] == 0x66 && span[5] == 0x74 && span[6] == 0x79 && span[7] == 0x70,
            _ => true
        };
    }

    private static HashSet<string> CollectPresentationBackgroundTargets(ZipArchive archive, string docExt)
    {
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (docExt.Equals(".pptx", StringComparison.OrdinalIgnoreCase))
        {
            XNamespace pNs = "http://schemas.openxmlformats.org/presentationml/2006/main";
            XNamespace aNs = "http://schemas.openxmlformats.org/drawingml/2006/main";
            XNamespace rNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

            foreach (var entry in archive.Entries)
            {
                var path = entry.FullName.Replace('\\', '/');
                if (!path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase) ||
                    !(path.StartsWith("ppt/slides/", StringComparison.OrdinalIgnoreCase) ||
                      path.StartsWith("ppt/slideLayouts/", StringComparison.OrdinalIgnoreCase) ||
                      path.StartsWith("ppt/slideMasters/", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                try
                {
                    using var stream = entry.Open();
                    var doc = XDocument.Load(stream);
                    var relIds = doc.Descendants(pNs + "bg")
                        .Descendants(aNs + "blip")
                        .SelectMany(b => new[] { b.Attribute(rNs + "embed")?.Value, b.Attribute(rNs + "link")?.Value })
                        .Where(id => !string.IsNullOrWhiteSpace(id))
                        .ToHashSet(StringComparer.Ordinal);

                    if (relIds.Count == 0)
                    {
                        continue;
                    }

                    var lastSlash = path.LastIndexOf('/');
                    var dir = lastSlash >= 0 ? path[..lastSlash] : string.Empty;
                    var fileName = lastSlash >= 0 ? path[(lastSlash + 1)..] : path;
                    var relsPath = string.IsNullOrEmpty(dir) ? $"_rels/{fileName}.rels" : $"{dir}/_rels/{fileName}.rels";

                    var relsEntry = archive.GetEntry(relsPath);
                    if (relsEntry is null)
                    {
                        continue;
                    }

                    using var relsStream = relsEntry.Open();
                    var relsDoc = XDocument.Load(relsStream);
                    foreach (var rel in relsDoc.Root?.Elements() ?? [])
                    {
                        var id = rel.Attribute("Id")?.Value;
                        var target = rel.Attribute("Target")?.Value;
                        if (id is not null && relIds.Contains(id) && !string.IsNullOrWhiteSpace(target))
                        {
                            targets.Add(NormalizeZipRelativePath(dir, target));
                        }
                    }
                }
                catch
                {
                    // Ignore malformed presentation XML
                }
            }
        }
        else if (docExt.Equals(".odp", StringComparison.OrdinalIgnoreCase))
        {
            XNamespace xlinkNs = "http://www.w3.org/1999/xlink";
            foreach (var xmlName in new[] { "styles.xml", "content.xml" })
            {
                var entry = archive.GetEntry(xmlName);
                if (entry is null)
                {
                    continue;
                }

                try
                {
                    using var stream = entry.Open();
                    var doc = XDocument.Load(stream);
                    foreach (var el in doc.Descendants())
                    {
                        var local = el.Name.LocalName;
                        if (!local.Equals("fill-image", StringComparison.OrdinalIgnoreCase) &&
                            !local.Equals("background-image", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var href = el.Attribute(xlinkNs + "href")?.Value;
                        if (!string.IsNullOrWhiteSpace(href))
                        {
                            targets.Add(href.Replace('\\', '/').TrimStart('.', '/'));
                        }
                    }
                }
                catch
                {
                    // Ignore malformed ODP XML
                }
            }
        }

        return targets;
    }

    private static string NormalizeZipRelativePath(string baseDir, string target)
    {
        var normalized = target.Replace('\\', '/');
        if (normalized.StartsWith('/'))
        {
            return normalized.TrimStart('/');
        }

        var parts = new List<string>(baseDir.Split('/', StringSplitOptions.RemoveEmptyEntries));
        foreach (var seg in normalized.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (seg == ".")
            {
                continue;
            }

            if (seg == "..")
            {
                if (parts.Count > 0)
                {
                    parts.RemoveAt(parts.Count - 1);
                }
            }
            else
            {
                parts.Add(seg);
            }
        }

        return string.Join('/', parts);
    }
}
