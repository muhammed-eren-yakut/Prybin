using System.Drawing;
using System.Text;
using Prybin.Core.Models;
using Prybin.Core.Services;
using Prybin.Core.Tests.Fixtures;

namespace Prybin.Core.Tests;

public sealed class AllFormatsVerificationTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"prybin_allfmt_{Guid.NewGuid():N}");

    public AllFormatsVerificationTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Theory]
    [InlineData(".docx")]
    [InlineData(".pptx")]
    [InlineData(".xlsx")]
    [InlineData(".epub")]
    [InlineData(".odt")]
    [InlineData(".odp")]
    [InlineData(".ods")]
    public async Task AllZipBasedFormats_ScanAndExtractAllMediaTypesByteExact(string ext)
    {
        var png = TestDocumentFactory.CreatePngBytes(120, 90, Color.Crimson);
        var jpg = TestDocumentFactory.CreateJpegBytes(140, 100, Color.ForestGreen);
        var gif = TestDocumentFactory.CreateGifBytes(80, 80, Color.Gold);
        var bmp = TestDocumentFactory.CreateBmpBytes(90, 70, Color.Navy);
        var mp3 = TestDocumentFactory.CreateMinimalMp3Bytes();
        var wav = TestDocumentFactory.CreateWavBytes();
        var mp4 = TestDocumentFactory.CreateMinimalMp4Bytes();
        var svg = TestDocumentFactory.CreateSvgBytes();
        var emf = TestDocumentFactory.CreateEmfBytes(100, 100);

        var docPath = Path.Combine(_tempDir, $"full{ext}");
        TestDocumentFactory.CreateZipDocument(
            docPath,
            ("nested/dir/img.png", png),
            ("media/photo.jpg", jpg),
            ("assets/anim.gif", gif),
            ("raw/bitmap.bmp", bmp),
            ("audio/track.mp3", mp3),
            ("audio/clip.wav", wav),
            ("video/movie.mp4", mp4),
            ("vectors/icon.svg", svg),
            ("vectors/diagram.emf", emf));

        using var coordinator = new ExtractionCoordinator();
        Assert.True(coordinator.IsSupportedFile(docPath));

        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false, Deduplicate = true, ConvertEmfToPng = false };
        var scan = await coordinator.ScanFilesAsync([docPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Equal(9, scan.Items.Count);

        var outDir = Path.Combine(_tempDir, $"out_{ext.TrimStart('.')}");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

        Assert.Equal(9, extracted.ExtractedCount);
        Assert.Equal(png, await File.ReadAllBytesAsync(Path.Combine(outDir, "img.png")));
        Assert.Equal(jpg, await File.ReadAllBytesAsync(Path.Combine(outDir, "photo.jpg")));
        Assert.Equal(gif, await File.ReadAllBytesAsync(Path.Combine(outDir, "anim.gif")));
        Assert.Equal(bmp, await File.ReadAllBytesAsync(Path.Combine(outDir, "bitmap.bmp")));
        Assert.Equal(mp3, await File.ReadAllBytesAsync(Path.Combine(outDir, "track.mp3")));
        Assert.Equal(wav, await File.ReadAllBytesAsync(Path.Combine(outDir, "clip.wav")));
        Assert.Equal(mp4, await File.ReadAllBytesAsync(Path.Combine(outDir, "movie.mp4")));
        Assert.Equal(svg, await File.ReadAllBytesAsync(Path.Combine(outDir, "icon.svg")));
        Assert.Equal(emf, await File.ReadAllBytesAsync(Path.Combine(outDir, "diagram.emf")));
    }

    [Theory]
    [InlineData(".docx")]
    [InlineData(".pptx")]
    [InlineData(".xlsx")]
    [InlineData(".epub")]
    [InlineData(".odt")]
    [InlineData(".odp")]
    [InlineData(".ods")]
    public async Task AllZipBasedFormats_CorruptedArchiveReturnsWarningWithoutCrash(string ext)
    {
        var badPath = Path.Combine(_tempDir, $"corrupt{ext}");
        await File.WriteAllTextAsync(badPath, "not a valid zip archive");

        using var coordinator = new ExtractionCoordinator();
        var scan = await coordinator.ScanFilesAsync([badPath], new ExtractionOptions());

        Assert.Single(scan.Warnings);
        Assert.Equal(DocumentWarningKind.Corrupted, scan.Warnings[0].Kind);
        Assert.Empty(scan.Items);
    }

    [Fact]
    public async Task Pdf_FlateDecode_ExtractsCorrectDimensions()
    {
        var pdfPath = Path.Combine(_tempDir, "flate.pdf");
        TestDocumentFactory.CreatePdfWithFlateImage(pdfPath, 96, 72);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Single(scan.Items);
        Assert.Equal(".png", scan.Items[0].Extension);

        var outDir = Path.Combine(_tempDir, "flate_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

        using var bmp = new Bitmap(extracted.OutputFiles[0]);
        Assert.Equal(96, bmp.Width);
        Assert.Equal(72, bmp.Height);
    }

    [Fact]
    public async Task Pdf_SmaskAndRawJpegOnSamePage_HandledPerObject()
    {
        var pdfPath = Path.Combine(_tempDir, "mixed_page.pdf");
        var jpeg = TestDocumentFactory.CreateJpegBytes(110, 90, Color.DarkCyan);
        TestDocumentFactory.CreatePdfWithSmaskAndRawJpegOnSamePage(pdfPath, jpeg, 110, 90);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Equal(2, scan.Items.Count);
        Assert.Contains(scan.Items, i => i.Extension == ".png");
        Assert.Contains(scan.Items, i => i.Extension == ".jpg");

        var outDir = Path.Combine(_tempDir, "mixed_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);
        Assert.Equal(2, extracted.ExtractedCount);

        var jpgFile = extracted.OutputFiles.Single(f => f.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(jpeg, await File.ReadAllBytesAsync(jpgFile));

        var pngFile = extracted.OutputFiles.Single(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase));
        using var bmp = new Bitmap(pngFile);
        Assert.True(bmp.GetPixel(5, 5).A < 255);
    }

    [Fact]
    public async Task Pdf_FormXObjectImage_ExtractsRecursively()
    {
        var pdfPath = Path.Combine(_tempDir, "form_xobj.pdf");
        var jpeg = TestDocumentFactory.CreateJpegBytes(100, 100, Color.Indigo);
        TestDocumentFactory.CreatePdfWithFormXObjectImage(pdfPath, jpeg, 100, 100);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Single(scan.Items);
        Assert.Equal(".jpg", scan.Items[0].Extension);

        var outDir = Path.Combine(_tempDir, "form_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);
        Assert.Equal(jpeg, await File.ReadAllBytesAsync(extracted.OutputFiles[0]));
    }

    [Fact]
    public async Task Pdf_EmbeddedAttachment_ExtractsByteExact()
    {
        var pdfPath = Path.Combine(_tempDir, "attachment.pdf");
        var payload = Encoding.UTF8.GetBytes("Prybin embedded attachment payload 12345!");
        TestDocumentFactory.CreatePdfWithEmbeddedAttachment(pdfPath, "notlar.txt", payload);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
        var scan = await coordinator.ScanFilesAsync([pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Single(scan.Items);
        Assert.Equal(MediaKind.Attachment, scan.Items[0].Kind);
        Assert.Equal("notlar.txt", scan.Items[0].OriginalName);

        var outDir = Path.Combine(_tempDir, "attach_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);
        Assert.Equal(payload, await File.ReadAllBytesAsync(extracted.OutputFiles[0]));
    }

    [Fact]
    public async Task TurkishUnicodePaths_SupportedForBothPdfAndZipFormats()
    {
        var turkishDir = Path.Combine(_tempDir, "Şüğöçı_Klasör");
        Directory.CreateDirectory(turkishDir);

        var png = TestDocumentFactory.CreatePngBytes(100, 100, Color.Coral);
        var jpeg = TestDocumentFactory.CreateJpegBytes(100, 100, Color.DarkGoldenrod);

        var docxPath = Path.Combine(turkishDir, "Örnek_Belge_Şüğöçı.docx");
        var pdfPath = Path.Combine(turkishDir, "Örnek_Sunum_Şüğöçı.pdf");
        TestDocumentFactory.CreateZipDocument(docxPath, ("word/media/gorsel.png", png));
        TestDocumentFactory.CreatePdfWithRawJpeg(pdfPath, jpeg, 100, 100);

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = false };
        var scan = await coordinator.ScanFilesAsync([docxPath, pdfPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Equal(2, scan.Items.Count);

        var outDir = Path.Combine(turkishDir, "Çıktı_Şüğöçı");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);
        Assert.Equal(2, extracted.ExtractedCount);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
