using System.Drawing;
using System.Text;
using Prybin.Core.Models;
using Prybin.Core.Services;
using Prybin.Core.Tests.Fixtures;

namespace Prybin.Core.Tests;

public sealed class ZipMediaExtractorTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"prybin_zip_tests_{Guid.NewGuid():N}");

    public ZipMediaExtractorTests()
    {
        Directory.CreateDirectory(_tempDir);
    }

    [Theory]
    [InlineData(".docx", "word/media/photo.png")]
    [InlineData(".pptx", "ppt/media/photo.png")]
    [InlineData(".xlsx", "xl/media/photo.png")]
    [InlineData(".epub", "OEBPS/images/photo.png")]
    [InlineData(".odt", "Pictures/photo.png")]
    public async Task ScanAndExtract_SupportsOfficeAndOpenFormats(string docExt, string entryPath)
    {
        var docPath = Path.Combine(_tempDir, $"sample{docExt}");
        var png = TestDocumentFactory.CreatePngBytes(120, 120, Color.Teal);
        var mp3 = TestDocumentFactory.CreateMinimalMp3Bytes();
        TestDocumentFactory.CreateZipDocument(docPath, (entryPath, png), ("media/audio.mp3", mp3));

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false };
        var scan = await coordinator.ScanFilesAsync([docPath], options);

        Assert.Empty(scan.Warnings);
        Assert.Equal(2, scan.Items.Count);

        var outDir = Path.Combine(_tempDir, $"out_{docExt.TrimStart('.')}");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

        Assert.Equal(2, extracted.ExtractedCount);
        Assert.True(File.Exists(Path.Combine(outDir, "photo.png")));
        Assert.True(File.Exists(Path.Combine(outDir, "audio.mp3")));
    }

    [Fact]
    public async Task Extract_SanitizesZipSlipEntryPath()
    {
        var docPath = Path.Combine(_tempDir, "slip.docx");
        var png = TestDocumentFactory.CreatePngBytes(100, 100, Color.Orange);
        TestDocumentFactory.CreateZipDocument(docPath, ("../../evil.png", png));

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false };
        var scan = await coordinator.ScanFilesAsync([docPath], options);

        var outDir = Path.Combine(_tempDir, "safe_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

        Assert.Single(extracted.OutputFiles);
        Assert.StartsWith(outDir, extracted.OutputFiles[0], StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(Path.Combine(outDir, "evil.png")));
    }

    [Fact]
    public async Task Extract_ConvertsEmfToPngWhenEnabled()
    {
        var docPath = Path.Combine(_tempDir, "vector.docx");
        var emf = TestDocumentFactory.CreateEmfBytes(100, 100);
        TestDocumentFactory.CreateZipDocument(docPath, ("word/media/diagram.emf", emf));

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, ConvertEmfToPng = true };
        var scan = await coordinator.ScanFilesAsync([docPath], options);

        Assert.Single(scan.Items);
        Assert.True(scan.Items[0].IsVectorFormat);

        var outDir = Path.Combine(_tempDir, "emf_out");
        var extracted = await coordinator.ExtractSelectedAsync(scan.Items, outDir, options);

        Assert.Single(extracted.OutputFiles);
        Assert.EndsWith(".png", extracted.OutputFiles[0], StringComparison.OrdinalIgnoreCase);
        var bytes = await File.ReadAllBytesAsync(extracted.OutputFiles[0]);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], bytes[..4]);
    }

    [Fact]
    public async Task PptxAndOdp_BackgroundReferences_DetectedAsLikelyBackground()
    {
        var solidBg = TestDocumentFactory.CreatePngBytes(120, 120, Color.DarkSlateBlue);
        var detailedPhoto = TestDocumentFactory.CreatePngBytes(120, 120, Color.White);
        using (var ms = new MemoryStream())
        {
            using var bmp = new Bitmap(120, 120);
            var rng = new Random(7);
            for (var y = 0; y < 120; y++)
            {
                for (var x = 0; x < 120; x++)
                {
                    bmp.SetPixel(x, y, Color.FromArgb(rng.Next(256), rng.Next(256), rng.Next(256)));
                }
            }
            bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            detailedPhoto = ms.ToArray();
        }

        var pptxPath = Path.Combine(_tempDir, "slides.pptx");
        var slideXml = """
            <p:sld xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main"
                   xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"
                   xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
              <p:cSld>
                <p:bg><p:bgPr><a:blipFill><a:blip r:embed="rIdBg"/></a:blipFill></p:bgPr></p:bg>
              </p:cSld>
            </p:sld>
            """;
        var slideRels = """
            <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
              <Relationship Id="rIdBg" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/image" Target="../media/bg.png"/>
            </Relationships>
            """;
        TestDocumentFactory.CreateZipDocument(
            pptxPath,
            ("ppt/slides/slide1.xml", Encoding.UTF8.GetBytes(slideXml)),
            ("ppt/slides/_rels/slide1.xml.rels", Encoding.UTF8.GetBytes(slideRels)),
            ("ppt/media/bg.png", solidBg),
            ("ppt/media/photo.png", detailedPhoto));

        var odpPath = Path.Combine(_tempDir, "slides.odp");
        var stylesXml = """
            <office:document-styles xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0"
                                    xmlns:draw="urn:oasis:names:tc:opendocument:xmlns:drawing:1.0"
                                    xmlns:xlink="http://www.w3.org/1999/xlink">
              <office:styles>
                <draw:fill-image draw:name="BgImg" xlink:href="Pictures/bg.png"/>
              </office:styles>
            </office:document-styles>
            """;
        TestDocumentFactory.CreateZipDocument(
            odpPath,
            ("styles.xml", Encoding.UTF8.GetBytes(stylesXml)),
            ("Pictures/bg.png", solidBg),
            ("Pictures/photo.png", detailedPhoto));

        using var coordinator = new ExtractionCoordinator();
        var options = new ExtractionOptions { SkipSmallIcons = false, SkipBackgrounds = true, Deduplicate = false };

        var pptxScan = await coordinator.ScanFilesAsync([pptxPath], options);
        Assert.Equal(2, pptxScan.Items.Count);
        Assert.True(pptxScan.Items.Single(i => i.OriginalName == "bg.png").IsLikelyBackground);
        Assert.False(pptxScan.Items.Single(i => i.OriginalName == "photo.png").IsLikelyBackground);

        var odpScan = await coordinator.ScanFilesAsync([odpPath], options);
        Assert.Equal(2, odpScan.Items.Count);
        Assert.True(odpScan.Items.Single(i => i.OriginalName == "bg.png").IsLikelyBackground);
        Assert.False(odpScan.Items.Single(i => i.OriginalName == "photo.png").IsLikelyBackground);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
