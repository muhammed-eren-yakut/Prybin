using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using Prybin.Core.Models;
using Prybin.Core.Security;
using Prybin.Core.Services;
using UglyToad.PdfPig;

namespace Prybin.Core.Extractors;

public sealed class PdfMediaExtractor : IMediaExtractor
{
    private sealed record PdfTarget(
        bool IsAttachment,
        int PageIndex,
        int[] ObjectPath,
        int AttachmentIndex,
        bool ExtractRawJpeg,
        bool HasSmask);

    private sealed record PdfPigImageHint(int Width, int Height, bool HasSmask, bool HasCmyk);

    public bool CanHandle(string filePath)
        => string.Equals(Path.GetExtension(filePath), ".pdf", StringComparison.OrdinalIgnoreCase);

    public async Task<ScanResult> ScanAsync(
        string filePath,
        ExtractionOptions options,
        ThumbnailService thumbnailService,
        CancellationToken ct = default)
    {
        var items = new List<MediaItem>();
        var warnings = new List<DocumentWarning>();

        var pdfPigHints = ReadPdfPigHints(filePath);

        await PdfiumNative.Gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            PdfiumNative.EnsureInitialized();
            var doc = PdfiumNative.FPDF_LoadDocument(filePath, null);
            if (doc == IntPtr.Zero)
            {
                var err = PdfiumNative.FPDF_GetLastError();
                var warnKind = err == PdfiumNative.FPDF_ERR_PASSWORD
                    ? DocumentWarningKind.Encrypted
                    : DocumentWarningKind.Corrupted;
                var msg = warnKind == DocumentWarningKind.Encrypted
                    ? "This file is encrypted and could not be opened."
                    : $"PDF could not be opened (error code: {err}).";
                warnings.Add(new DocumentWarning(filePath, warnKind, msg));
                return new ScanResult { Items = items, Warnings = warnings, ScannedFileCount = 1 };
            }

            try
            {
                var pageCount = PdfiumNative.FPDF_GetPageCount(doc);
                var imageCounter = 0;

                for (var p = 0; p < pageCount; p++)
                {
                    ct.ThrowIfCancellationRequested();
                    var page = PdfiumNative.FPDF_LoadPage(doc, p);
                    if (page == IntPtr.Zero)
                    {
                        continue;
                    }

                    try
                    {
                        var pageW = PdfiumNative.FPDF_GetPageWidthF(page);
                        var pageH = PdfiumNative.FPDF_GetPageHeightF(page);
                        var pageArea = pageW > 0 && pageH > 0 ? (double)pageW * pageH : 0.0;
                        var hintsForPage = pdfPigHints.GetValueOrDefault(p) ?? [];

                        var objCount = PdfiumNative.FPDFPage_CountObjects(page);
                        for (var i = 0; i < objCount; i++)
                        {
                            ct.ThrowIfCancellationRequested();
                            var obj = PdfiumNative.FPDFPage_GetObject(page, i);
                            if (obj == IntPtr.Zero)
                            {
                                continue;
                            }

                            ScanObjectRecursive(
                                doc, page, obj, p, [i],
                                filePath, thumbnailService,
                                pageArea, hintsForPage,
                                ref imageCounter, items, ct);
                        }
                    }
                    finally
                    {
                        PdfiumNative.FPDF_ClosePage(page);
                    }
                }

                // Embedded attachments
                var attachCount = PdfiumNative.FPDFDoc_GetAttachmentCount(doc);
                for (var a = 0; a < attachCount; a++)
                {
                    ct.ThrowIfCancellationRequested();
                    var attachment = PdfiumNative.FPDFDoc_GetAttachment(doc, a);
                    if (attachment == IntPtr.Zero)
                    {
                        continue;
                    }

                    var rawName = GetAttachmentName(attachment);
                    var bytes = GetAttachmentBytes(attachment);
                    if (bytes.Length == 0)
                    {
                        continue;
                    }

                    var ext = Path.GetExtension(rawName);
                    if (string.IsNullOrEmpty(ext))
                    {
                        ext = ".bin";
                    }

                    var hash = DeduplicationService.ComputeSha256Hex(bytes);
                    var itemId = Guid.NewGuid().ToString("N");
                    var kind = IsImageExtension(ext) ? MediaKind.Image : MediaKind.Attachment;

                    string? previewPath = null;
                    var w = 0;
                    var h = 0;
                    if (kind == MediaKind.Image)
                    {
                        using var ms = new MemoryStream(bytes);
                        (previewPath, w, h) = thumbnailService.TryCreateThumbnail(ms, itemId, ext);
                    }

                    items.Add(new MediaItem
                    {
                        Id = itemId,
                        SourceDocumentPath = filePath,
                        SourceKey = $"attachment:{a}:{rawName}",
                        OriginalName = SecurityGuard.SanitizeFileName(rawName, $"attachment_{a + 1}", ext),
                        Extension = ext.ToLowerInvariant(),
                        Kind = kind,
                        SizeBytes = bytes.LongLength,
                        Width = w,
                        Height = h,
                        Sha256Hash = hash,
                        PreviewImagePath = previewPath,
                        ExtractorTag = new PdfTarget(true, -1, [], a, false, false)
                    });
                }
            }
            finally
            {
                PdfiumNative.FPDF_CloseDocument(doc);
            }
        }
        finally
        {
            PdfiumNative.Gate.Release();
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
        var results = await ExtractBatchAsync(
            item.SourceDocumentPath,
            [(item, () => destination)],
            options,
            ct,
            disposeStreams: false).ConfigureAwait(false);

        return results.Count > 0 ? results[0].BytesWritten : 0;
    }

    public Task<IReadOnlyList<(MediaItem Item, long BytesWritten)>> ExtractBatchAsync(
        string sourceDocumentPath,
        IReadOnlyList<(MediaItem Item, Func<Stream> OpenDestination)> batch,
        ExtractionOptions options,
        CancellationToken ct = default)
        => ExtractBatchAsync(sourceDocumentPath, batch, options, ct, disposeStreams: true);

    private static async Task<IReadOnlyList<(MediaItem Item, long BytesWritten)>> ExtractBatchAsync(
        string sourceDocumentPath,
        IReadOnlyList<(MediaItem Item, Func<Stream> OpenDestination)> batch,
        ExtractionOptions options,
        CancellationToken ct,
        bool disposeStreams)
    {
        var results = new List<(MediaItem, long)>(batch.Count);

        await PdfiumNative.Gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            PdfiumNative.EnsureInitialized();
            var doc = PdfiumNative.FPDF_LoadDocument(sourceDocumentPath, null);
            if (doc == IntPtr.Zero)
            {
                throw new InvalidOperationException("PDF could not be reopened for extraction.");
            }

            try
            {
                foreach (var (item, openDest) in batch)
                {
                    ct.ThrowIfCancellationRequested();
                    if (item.ExtractorTag is not PdfTarget target)
                    {
                        throw new InvalidOperationException("Missing PDF extractor target.");
                    }

                    byte[] data;
                    if (target.IsAttachment)
                    {
                        var attachment = PdfiumNative.FPDFDoc_GetAttachment(doc, target.AttachmentIndex);
                        data = attachment != IntPtr.Zero ? GetAttachmentBytes(attachment) : [];
                    }
                    else
                    {
                        var page = PdfiumNative.FPDF_LoadPage(doc, target.PageIndex);
                        if (page == IntPtr.Zero)
                        {
                            throw new InvalidOperationException($"Could not load page {target.PageIndex}.");
                        }

                        try
                        {
                            var obj = ResolveObjectPath(page, target.ObjectPath);
                            if (obj == IntPtr.Zero)
                            {
                                throw new InvalidOperationException("Could not resolve PDF image object.");
                            }

                            data = target.ExtractRawJpeg
                                ? GetRawImageBytes(obj)
                                : RenderImageObjectToPngBytes(doc, page, obj, target.HasSmask);
                        }
                        finally
                        {
                            PdfiumNative.FPDF_ClosePage(page);
                        }
                    }

                    var dest = openDest();
                    try
                    {
                        await dest.WriteAsync(data, ct).ConfigureAwait(false);
                        results.Add((item, data.LongLength));
                    }
                    finally
                    {
                        if (disposeStreams)
                        {
                            await dest.DisposeAsync().ConfigureAwait(false);
                        }
                    }
                }
            }
            finally
            {
                PdfiumNative.FPDF_CloseDocument(doc);
            }
        }
        finally
        {
            PdfiumNative.Gate.Release();
        }

        return results;
    }

    private static void ScanObjectRecursive(
        IntPtr doc,
        IntPtr page,
        IntPtr obj,
        int pageIndex,
        int[] path,
        string filePath,
        ThumbnailService thumbnailService,
        double pageArea,
        List<PdfPigImageHint> hintsForPage,
        ref int imageCounter,
        List<MediaItem> items,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var type = PdfiumNative.FPDFPageObj_GetType(obj);

        if (type == PdfiumNative.FPDF_PAGEOBJ_FORM)
        {
            var nestedCount = PdfiumNative.FPDFFormObj_CountObjects(obj);
            for (uint j = 0; j < nestedCount; j++)
            {
                var nested = PdfiumNative.FPDFFormObj_GetObject(obj, j);
                if (nested != IntPtr.Zero)
                {
                    var nextPath = new int[path.Length + 1];
                    path.CopyTo(nextPath, 0);
                    nextPath[^1] = (int)j;
                    ScanObjectRecursive(doc, page, nested, pageIndex, nextPath, filePath, thumbnailService, pageArea, hintsForPage, ref imageCounter, items, ct);
                }
            }
            return;
        }

        if (type != PdfiumNative.FPDF_PAGEOBJ_IMAGE)
        {
            return;
        }

        imageCounter++;
        PdfiumNative.FPDFImageObj_GetImageMetadata(obj, page, out var meta);
        var filters = GetImageFilters(obj);

        // Object-level SMask & CMYK matching by dimensions; consume matched hint so same-size images on one page stay isolated
        var matchIdx = hintsForPage.FindIndex(h => h.Width == (int)meta.width && h.Height == (int)meta.height);
        PdfPigImageHint? matchingHint = null;
        if (matchIdx >= 0)
        {
            matchingHint = hintsForPage[matchIdx];
            hintsForPage.RemoveAt(matchIdx);
        }
        var hasSmask = matchingHint?.HasSmask ?? false;
        var isCmyk = meta.colorspace == 3 || (matchingHint?.HasCmyk ?? false);

        var isSingleDct = filters.Count == 1 && string.Equals(filters[0], "DCTDecode", StringComparison.Ordinal);
        var extractRawJpeg = isSingleDct && !hasSmask && !isCmyk;

        byte[] payloadBytes;
        string ext;
        if (extractRawJpeg)
        {
            payloadBytes = GetRawImageBytes(obj);
            if (payloadBytes.Length < 4 || payloadBytes[0] != 0xFF || payloadBytes[1] != 0xD8)
            {
                extractRawJpeg = false;
                payloadBytes = RenderImageObjectToPngBytes(doc, page, obj, hasSmask);
                ext = ".png";
            }
            else
            {
                ext = ".jpg";
            }
        }
        else
        {
            payloadBytes = RenderImageObjectToPngBytes(doc, page, obj, hasSmask);
            ext = ".png";
        }

        if (payloadBytes.Length == 0)
        {
            return;
        }

        var coverage = 0.0;
        if (pageArea > 0 && PdfiumNative.FPDFPageObj_GetBounds(obj, out var left, out var bottom, out var right, out var top))
        {
            var objArea = Math.Abs((double)(right - left) * (top - bottom));
            coverage = Math.Clamp(objArea / pageArea, 0.0, 1.0);
        }

        var isLikelyBackground = BackgroundDetector.AnalyzeIsLikelyBackground(payloadBytes, coverage);

        var hash = DeduplicationService.ComputeSha256Hex(payloadBytes);
        var itemId = Guid.NewGuid().ToString("N");
        using var ms = new MemoryStream(payloadBytes);
        var (previewPath, thumbW, thumbH) = thumbnailService.TryCreateThumbnail(ms, itemId, ext);

        var width = meta.width > 0 ? (int)meta.width : thumbW;
        var height = meta.height > 0 ? (int)meta.height : thumbH;

        items.Add(new MediaItem
        {
            Id = itemId,
            SourceDocumentPath = filePath,
            SourceKey = $"pdf:p{pageIndex + 1}:{string.Join('.', path)}",
            OriginalName = $"page{pageIndex + 1:D2}_img{imageCounter:D2}{ext}",
            Extension = ext,
            Kind = MediaKind.Image,
            SizeBytes = payloadBytes.LongLength,
            Width = width,
            Height = height,
            Sha256Hash = hash,
            IsLikelyBackground = isLikelyBackground,
            PageCoverageRatio = coverage,
            PreviewImagePath = previewPath,
            ExtractorTag = new PdfTarget(false, pageIndex, path, -1, extractRawJpeg, hasSmask)
        });
    }

    private static IntPtr ResolveObjectPath(IntPtr page, int[] path)
    {
        if (path.Length == 0)
        {
            return IntPtr.Zero;
        }

        var current = PdfiumNative.FPDFPage_GetObject(page, path[0]);
        for (var i = 1; i < path.Length && current != IntPtr.Zero; i++)
        {
            current = PdfiumNative.FPDFFormObj_GetObject(current, (uint)path[i]);
        }

        return current;
    }

    private static unsafe List<string> GetImageFilters(IntPtr imageObj)
    {
        var count = PdfiumNative.FPDFImageObj_GetImageFilterCount(imageObj);
        var list = new List<string>(Math.Max(0, count));
        for (var i = 0; i < count; i++)
        {
            var len = PdfiumNative.FPDFImageObj_GetImageFilter(imageObj, i, null, 0);
            if (len <= 1)
            {
                continue;
            }

            var buf = new byte[len];
            fixed (byte* ptr = buf)
            {
                PdfiumNative.FPDFImageObj_GetImageFilter(imageObj, i, ptr, len);
            }

            var name = Encoding.ASCII.GetString(buf).TrimEnd('\0');
            if (!string.IsNullOrEmpty(name))
            {
                list.Add(name);
            }
        }

        return list;
    }

    private static unsafe byte[] GetRawImageBytes(IntPtr imageObj)
    {
        var len = PdfiumNative.FPDFImageObj_GetImageDataRaw(imageObj, null, 0);
        if (len == 0)
        {
            return [];
        }

        var buf = new byte[len];
        fixed (byte* ptr = buf)
        {
            PdfiumNative.FPDFImageObj_GetImageDataRaw(imageObj, ptr, len);
        }

        return buf;
    }

    private static byte[] RenderImageObjectToPngBytes(IntPtr doc, IntPtr page, IntPtr imageObj, bool hasSmask)
    {
        // When there is no SMask, FPDFImageObj_GetBitmap returns the deterministic raw decoded image
        // without page clipping/matrix artifacts, ensuring identical images across pages hash identically.
        if (!hasSmask)
        {
            var directBitmap = PdfiumNative.FPDFImageObj_GetBitmap(imageObj);
            if (directBitmap != IntPtr.Zero)
            {
                try
                {
                    return EncodePdfiumBitmapToPng(directBitmap);
                }
                finally
                {
                    PdfiumNative.FPDFBitmap_Destroy(directBitmap);
                }
            }
        }

        PdfiumNative.FPDFImageObj_GetImageMetadata(imageObj, page, out var meta);
        var hasOriginalMatrix = PdfiumNative.FPDFPageObj_GetMatrix(imageObj, out var originalMatrix);
        var bitmap = IntPtr.Zero;

        try
        {
            if (hasOriginalMatrix && meta.width > 0 && meta.height > 0)
            {
                var nativeMatrix = new PdfiumNative.FS_MATRIX
                {
                    a = meta.width,
                    b = 0,
                    c = 0,
                    d = meta.height,
                    e = 0,
                    f = 0
                };
                PdfiumNative.FPDFPageObj_SetMatrix(imageObj, in nativeMatrix);
            }

            bitmap = PdfiumNative.FPDFImageObj_GetRenderedBitmap(doc, page, imageObj);
            if (bitmap == IntPtr.Zero)
            {
                bitmap = PdfiumNative.FPDFImageObj_GetBitmap(imageObj);
            }

            if (bitmap == IntPtr.Zero)
            {
                return [];
            }

            return EncodePdfiumBitmapToPng(bitmap);
        }
        finally
        {
            if (bitmap != IntPtr.Zero)
            {
                PdfiumNative.FPDFBitmap_Destroy(bitmap);
            }

            if (hasOriginalMatrix)
            {
                PdfiumNative.FPDFPageObj_SetMatrix(imageObj, in originalMatrix);
            }
        }
    }

    private static unsafe byte[] EncodePdfiumBitmapToPng(IntPtr pdfiumBitmap)
    {
        var width = PdfiumNative.FPDFBitmap_GetWidth(pdfiumBitmap);
        var height = PdfiumNative.FPDFBitmap_GetHeight(pdfiumBitmap);
        var stride = PdfiumNative.FPDFBitmap_GetStride(pdfiumBitmap);
        var format = PdfiumNative.FPDFBitmap_GetFormat(pdfiumBitmap);
        var bufferPtr = PdfiumNative.FPDFBitmap_GetBuffer(pdfiumBitmap);

        if (width <= 0 || height <= 0 || bufferPtr == IntPtr.Zero)
        {
            return [];
        }

        var pixelFormat = format switch
        {
            PdfiumNative.FPDFBitmap_BGRA => PixelFormat.Format32bppArgb,
            PdfiumNative.FPDFBitmap_BGRx => PixelFormat.Format32bppRgb,
            PdfiumNative.FPDFBitmap_BGR => PixelFormat.Format24bppRgb,
            _ => PixelFormat.Format32bppArgb
        };

        if (format == PdfiumNative.FPDFBitmap_Gray)
        {
            using var grayBmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            var rect = new Rectangle(0, 0, width, height);
            var bmpData = grayBmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                var srcBase = (byte*)bufferPtr;
                var dstBase = (byte*)bmpData.Scan0;
                for (var y = 0; y < height; y++)
                {
                    var srcRow = srcBase + (y * stride);
                    var dstRow = dstBase + (y * bmpData.Stride);
                    for (var x = 0; x < width; x++)
                    {
                        var v = srcRow[x];
                        dstRow[x * 4 + 0] = v;
                        dstRow[x * 4 + 1] = v;
                        dstRow[x * 4 + 2] = v;
                        dstRow[x * 4 + 3] = 255;
                    }
                }
            }
            finally
            {
                grayBmp.UnlockBits(bmpData);
            }

            using var grayMs = new MemoryStream();
            grayBmp.Save(grayMs, ImageFormat.Png);
            return grayMs.ToArray();
        }

        using var bmp = new Bitmap(width, height, pixelFormat);
        var lockRect = new Rectangle(0, 0, width, height);
        var data = bmp.LockBits(lockRect, ImageLockMode.WriteOnly, pixelFormat);
        try
        {
            var bytesPerRow = Math.Min(stride, data.Stride);
            var srcPtr = (byte*)bufferPtr;
            var dstPtr = (byte*)data.Scan0;
            for (var y = 0; y < height; y++)
            {
                Buffer.MemoryCopy(srcPtr + (y * stride), dstPtr + (y * data.Stride), data.Stride, bytesPerRow);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }

        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    private static unsafe string GetAttachmentName(IntPtr attachment)
    {
        var lenBytes = PdfiumNative.FPDFAttachment_GetName(attachment, null, 0);
        if (lenBytes <= 2)
        {
            return "attachment.bin";
        }

        var charCount = (int)(lenBytes / 2);
        var chars = new char[charCount];
        fixed (char* ptr = chars)
        {
            PdfiumNative.FPDFAttachment_GetName(attachment, ptr, lenBytes);
        }

        return new string(chars).TrimEnd('\0');
    }

    private static unsafe byte[] GetAttachmentBytes(IntPtr attachment)
    {
        if (!PdfiumNative.FPDFAttachment_GetFile(attachment, null, 0, out var len) || len == 0)
        {
            return [];
        }

        var buf = new byte[len];
        fixed (byte* ptr = buf)
        {
            if (!PdfiumNative.FPDFAttachment_GetFile(attachment, ptr, len, out _))
            {
                return [];
            }
        }

        return buf;
    }

    private static Dictionary<int, List<PdfPigImageHint>> ReadPdfPigHints(string filePath)
    {
        var result = new Dictionary<int, List<PdfPigImageHint>>();
        try
        {
            using var doc = PdfDocument.Open(filePath);
            for (var i = 0; i < doc.NumberOfPages; i++)
            {
                var page = doc.GetPage(i + 1);
                var list = new List<PdfPigImageHint>();
                foreach (var img in page.GetImages())
                {
                    var hasSmask = img.ImageDictionary.ContainsKey(UglyToad.PdfPig.Tokens.NameToken.Smask);
                    var hasCmyk = img.ColorSpaceDetails?.Type == UglyToad.PdfPig.Graphics.Colors.ColorSpace.DeviceCMYK;
                    list.Add(new PdfPigImageHint(img.WidthInSamples, img.HeightInSamples, hasSmask, hasCmyk));
                }

                result[i] = list;
            }
        }
        catch
        {
            // Non-fatal; PDFium handles the document directly.
        }

        return result;
    }

    private static bool IsImageExtension(string ext)
        => ext.ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".gif" or ".bmp" or ".webp" or ".tif" or ".tiff";
}
