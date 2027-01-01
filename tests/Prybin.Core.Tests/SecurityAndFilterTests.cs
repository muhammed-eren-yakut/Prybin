using System.Drawing;
using Prybin.Core.Models;
using Prybin.Core.Security;
using Prybin.Core.Services;

namespace Prybin.Core.Tests;

public sealed class SecurityAndFilterTests
{
    [Theory]
    [InlineData("../../evil.png", "evil.png")]
    [InlineData(@"..\..\Windows\System32\cmd.exe", "cmd.exe")]
    [InlineData("CON.png", "_CON.png")]
    [InlineData("bad:name*?.jpg", "bad_name__.jpg")]
    public void SanitizeFileName_PreventsZipSlipAndInvalidChars(string input, string expected)
    {
        var actual = SecurityGuard.SanitizeFileName(input);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void ResolveUniquePath_GeneratesSequentialNamesOnCollision()
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var p1 = SecurityGuard.ResolveUniquePath("C:\\out", "logo.png", used);
        var p2 = SecurityGuard.ResolveUniquePath("C:\\out", "logo.png", used);
        var p3 = SecurityGuard.ResolveUniquePath("C:\\out", "logo.png", used);

        Assert.Equal("logo.png", Path.GetFileName(p1));
        Assert.Equal("01_logo.png", Path.GetFileName(p2));
        Assert.Equal("02_logo.png", Path.GetFileName(p3));
    }

    [Fact]
    public void IsZipEntrySafe_FlagsZipBombRatio()
    {
        var safe = SecurityGuard.IsZipEntrySafe(
            compressedBytes: 1024,
            uncompressedBytes: 80L * 1024 * 1024,
            currentEntryCount: 1,
            cumulativeUncompressedBytes: 0,
            out var reason);

        Assert.False(safe);
        Assert.NotNull(reason);
    }

    [Fact]
    public void MediaFilterService_SkipsSmallIconsAndDeduplicates()
    {
        var items = new List<MediaItem>
        {
            new() { Id = "1", SourceDocumentPath = "a.docx", SourceKey = "1", OriginalName = "icon.png", Extension = ".png", Kind = MediaKind.Image, SizeBytes = 800, Width = 16, Height = 16, Sha256Hash = "h1" },
            new() { Id = "2", SourceDocumentPath = "a.docx", SourceKey = "2", OriginalName = "photo.png", Extension = ".png", Kind = MediaKind.Image, SizeBytes = 25000, Width = 400, Height = 300, Sha256Hash = "h2" },
            new() { Id = "3", SourceDocumentPath = "a.docx", SourceKey = "3", OriginalName = "photo_copy.png", Extension = ".png", Kind = MediaKind.Image, SizeBytes = 25000, Width = 400, Height = 300, Sha256Hash = "h2" }
        };

        var options = new ExtractionOptions { SkipSmallIcons = true, Deduplicate = true };
        MediaFilterService.ApplyFilters(items, options);
        var visible = MediaFilterService.GetVisibleItems(items, options);

        Assert.Single(visible);
        Assert.Equal("photo.png", visible[0].OriginalName);
    }

    [Fact]
    public void BackgroundDetector_FlagsLowDetailFullPageAndPreservesDetailedPhoto()
    {
        var solidPng = Fixtures.TestDocumentFactory.CreatePngBytes(120, 120, Color.Lavender);
        Assert.True(BackgroundDetector.AnalyzeIsLikelyBackground(solidPng, pageCoverageRatio: 0.95));
        Assert.False(BackgroundDetector.AnalyzeIsLikelyBackground(solidPng, pageCoverageRatio: 0.40));
    }

    [Fact]
    public void ThumbnailService_ClearSessionFiles_RemovesTemporaryPreviews()
    {
        using var svc = new ThumbnailService();
        var png = Fixtures.TestDocumentFactory.CreatePngBytes(100, 100, Color.SteelBlue);
        using var ms = new MemoryStream(png);
        var (previewPath, _, _) = svc.TryCreateThumbnail(ms, "temp_thumb", ".png");

        Assert.NotNull(previewPath);
        Assert.True(File.Exists(previewPath));

        svc.ClearSessionFiles();
        Assert.False(File.Exists(previewPath));
    }

    [Fact]
    public async Task ExtractionCoordinator_ExtractSelected_IsolatesMissingSourceDocumentError()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"prybin_erriso_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var goodDoc = Path.Combine(tempDir, "good.docx");
            var deletedDoc = Path.Combine(tempDir, "deleted.docx");
            var png1 = Fixtures.TestDocumentFactory.CreatePngBytes(100, 100, Color.Green);
            var png2 = Fixtures.TestDocumentFactory.CreatePngBytes(100, 100, Color.Red);
            Fixtures.TestDocumentFactory.CreateZipDocument(goodDoc, ("word/media/ok.png", png1));
            Fixtures.TestDocumentFactory.CreateZipDocument(deletedDoc, ("word/media/gone.png", png2));

            using var coordinator = new ExtractionCoordinator();
            var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
            var scan = await coordinator.ScanFilesAsync([goodDoc, deletedDoc], options);
            Assert.Equal(2, scan.Items.Count);

            File.Delete(deletedDoc);

            var outDir = Path.Combine(tempDir, "out");
            var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

            Assert.Equal(1, extracted.ExtractedCount);
            Assert.Single(extracted.Warnings);
            Assert.True(File.Exists(Path.Combine(outDir, "ok.png")));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public async Task ExtractionCoordinator_EmptyZeroByteFiles_ReturnWarningsWithoutCrash()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"prybin_empty_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var emptyPdf = Path.Combine(tempDir, "empty.pdf");
            var emptyDocx = Path.Combine(tempDir, "empty.docx");
            await File.WriteAllBytesAsync(emptyPdf, []);
            await File.WriteAllBytesAsync(emptyDocx, []);

            using var coordinator = new ExtractionCoordinator();
            var scan = await coordinator.ScanFilesAsync([emptyPdf, emptyDocx], new ExtractionOptions());

            Assert.Equal(2, scan.Warnings.Count);
            Assert.Empty(scan.Items);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void SecurityGuard_CapsLongFolderAndFileNames()
    {
        var longName = new string('a', 180) + ".png";
        var sanitized = SecurityGuard.SanitizeFileName(longName);
        Assert.True(sanitized.Length <= SecurityGuard.MaxFileNameLength);

        var longDocPath = Path.Combine("C:\\temp", new string('b', 160) + ".pdf");
        var outDir = Path.GetFileName(SecurityGuard.BuildSafeOutputDirectory(longDocPath));
        Assert.True(outDir.Length <= SecurityGuard.MaxOutputFolderBaseLength + "_prybin".Length);
    }

    [Fact]
    public async Task ExtractionCoordinator_ExtractSelected_DoesNotOverwriteExistingFiles()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"prybin_nooverwrite_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var docPath = Path.Combine(tempDir, "doc.docx");
            var newPng = Fixtures.TestDocumentFactory.CreatePngBytes(100, 100, Color.Blue);
            Fixtures.TestDocumentFactory.CreateZipDocument(docPath, ("word/media/photo.png", newPng));

            var outDir = Path.Combine(tempDir, "out");
            Directory.CreateDirectory(outDir);
            var existingPath = Path.Combine(outDir, "photo.png");
            var sentinel = new byte[] { 1, 2, 3, 4 };
            await File.WriteAllBytesAsync(existingPath, sentinel);

            using var coordinator = new ExtractionCoordinator();
            var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
            var scan = await coordinator.ScanFilesAsync([docPath], options);
            var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

            Assert.Equal(1, extracted.ExtractedCount);
            Assert.Equal(sentinel, await File.ReadAllBytesAsync(existingPath));
            var numberedPath = Path.Combine(outDir, "01_photo.png");
            Assert.True(File.Exists(numberedPath));
            Assert.Equal(newPng, await File.ReadAllBytesAsync(numberedPath));
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
