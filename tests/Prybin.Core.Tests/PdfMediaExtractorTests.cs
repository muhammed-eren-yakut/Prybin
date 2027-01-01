using System.Drawing;
using Prybin.Core.Models;
using Prybin.Core.Services;
using Prybin.Core.Tests.Fixtures;

namespace Prybin.Core.Tests;

public sealed class PdfMediaExtractorTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"prybin_pdf_tests_{Guid.NewGuid():N}");

    public PdfMediaExtractorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public async Task Pdf_PreservesRawJpegAndDeduplicatesRepeatedPages()
    {
        var pdfPath = Path.Combine(_tempDir, "repeated.pdf");
        var jpeg = TestDocumentFactory.CreateJpegBytes(120, 80, Color.RoyalBlue);
        TestDocumentFactory.CreatePdfWithRawJpeg(pdfPath, jpeg, 120, 80, repeatPages: 4);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, Deduplicate = true };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Equal(4, scan.Items.Count);

        var visible = MediaFilterService.GetVisibleItems(scan.Items, options);
        Assert.Single(visible);
        Assert.Equal(".jpg", visible[0].Extension);

        var outDir = Path.Combine(_tempDir, "jpeg_out");
        var extracted = await coordinator.ExtractSelectedAsync(visible, outDir, options);
        Assert.Single(extracted.OutputFiles);

        var extractedBytes = await File.ReadAllBytesAsync(extracted.OutputFiles[0]);
        Assert.Equal(jpeg, extractedBytes);
    }

    [Fact]
    public async Task Pdf_CompositesSmaskTransparencyIntoPng()
    {
        var pdfPath = Path.Combine(_tempDir, "smask.pdf");
        TestDocumentFactory.CreatePdfWithSmask(pdfPath, 80, 80);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Single(scan.Items);
        Assert.Equal(".png", scan.Items[0].Extension);

        var outDir = Path.Combine(_tempDir, "smask_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

        using var bmp = new Bitmap(extracted.OutputFiles[0]);
        Assert.Equal(80, bmp.Width);
        Assert.Equal(80, bmp.Height);

        var topPixel = bmp.GetPixel(10, 5);
        var bottomPixel = bmp.GetPixel(10, 70);
        Assert.True(topPixel.A < 255, $"Expected transparent alpha from SMask, got A={topPixel.A}");
        Assert.Equal(255, bottomPixel.A);
    }

    [Fact]
    public async Task Pdf_ConvertsCmykToRgbPng()
    {
        var pdfPath = Path.Combine(_tempDir, "cmyk.pdf");
        TestDocumentFactory.CreatePdfWithCmykImage(pdfPath, 64, 64);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Single(scan.Items);

        var outDir = Path.Combine(_tempDir, "cmyk_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

        using var bmp = new Bitmap(extracted.OutputFiles[0]);
        var pixel = bmp.GetPixel(32, 32);
        Assert.True(pixel.R > 180 && pixel.G < 80 && pixel.B < 80, $"Expected reddish RGB from CMYK(0,255,255,0), got {pixel}");
    }

    [Fact]
    public async Task Pdf_EncryptedOrCorruptedDoesNotCrash()
    {
        var encPath = Path.Combine(_tempDir, "encrypted.pdf");
        var badPath = Path.Combine(_tempDir, "corrupted.pdf");
        TestDocumentFactory.CreateEncryptedPdfStub(encPath);
        await File.WriteAllTextAsync(badPath, "not a pdf");

        using var coordinator = new ExtractionCoordinator();
        var scan = await coordinator.ScanFilesAsync([encPath, badPath], new ExtractionOptions());

        Assert.Equal(2, scan.Warnings.Count);
        Assert.Contains(scan.Warnings, w => w.Kind == DocumentWarningKind.Encrypted);
        Assert.Contains(scan.Warnings, w => w.Kind == DocumentWarningKind.Corrupted);
    }

    [Fact]
    public async Task Pdf_RepeatedBackground_DeduplicatesToSingleAndFiltersWhenSkipBackgroundsEnabled()
    {
        var pdfPath = Path.Combine(_tempDir, "bg_repeated.pdf");
        TestDocumentFactory.CreatePdfWithRepeatedBackground(pdfPath, 120, 120, repeatPages: 4);

        using var coordinator = new ExtractionCoordinator();
        var scan = await coordinator.ScanFilesAsync([pdfPath], new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = true, Deduplicate = true });

        Assert.Empty(scan.Warnings);
        Assert.Equal(4, scan.Items.Count);
        Assert.Single(scan.Items, i => !i.IsDuplicate);
        Assert.All(scan.Items, i => Assert.True(i.IsLikelyBackground));

        // Hidden when SkipBackgrounds = true
        Assert.Empty(MediaFilterService.GetVisibleItems(scan.Items, new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = true, Deduplicate = true }));
        // Visible (as single deduplicated item) when SkipBackgrounds = false
        Assert.Single(MediaFilterService.GetVisibleItems(scan.Items, new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false, Deduplicate = true }));
    }

    [Fact]
    public async Task Pdf_FullPageDetailedPhoto_IsNotFilteredAsBackground()
    {
        var pdfPath = Path.Combine(_tempDir, "fullpage_photo.pdf");
        TestDocumentFactory.CreatePdfWithFullPageDetailedPhoto(pdfPath, 120, 120);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = true };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Single(scan.Items);
        Assert.False(scan.Items[0].IsLikelyBackground);
        Assert.Single(MediaFilterService.GetVisibleItems(scan.Items, options));
    }

    [Fact]
    public async Task LoadPreviewBytesAsync_ReturnsValidImageBytes()
    {
        var pdfPath = Path.Combine(_tempDir, "preview.pdf");
        var jpeg = TestDocumentFactory.CreateJpegBytes(320, 240, Color.MediumPurple);
        TestDocumentFactory.CreatePdfWithRawJpeg(pdfPath, jpeg, 320, 240, repeatPages: 1);

        using var coordinator = new ExtractionCoordinator();
        var scan = await coordinator.ScanFilesAsync([pdfPath], new ExtractionOptions { SkipSmallIcons = false });

        Assert.Single(scan.Items);
        var previewBytes = await coordinator.LoadPreviewBytesAsync(scan.Items[0]);

        Assert.NotNull(previewBytes);
        Assert.Equal(jpeg, previewBytes);
    }

    [Fact]
    public async Task Pdf_SameDimensionsSmaskAndRawJpeg_DoNotLeakHints()
    {
        var pdfPath = Path.Combine(_tempDir, "same_dim_mixed.pdf");
        var jpeg = TestDocumentFactory.CreateJpegBytes(128, 128, Color.Crimson);
        TestDocumentFactory.CreatePdfWithSmaskAndRawJpegOnSamePage(pdfPath, jpeg, 128, 128);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Equal(2, scan.Items.Count);
        Assert.Single(scan.Items, i => i.Extension == ".png");
        Assert.Single(scan.Items, i => i.Extension == ".jpg");
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
