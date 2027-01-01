using System.Drawing;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Text;

namespace Prybin.Core.Tests.Fixtures;

internal static class TestDocumentFactory
{
    public static byte[] CreatePngBytes(int width, int height, Color color)
    {
        using var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(color);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    public static byte[] CreateJpegBytes(int width, int height, Color color)
    {
        using var bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(color);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Jpeg);
        return ms.ToArray();
    }

    public static byte[] CreateGifBytes(int width, int height, Color color)
    {
        using var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(color);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Gif);
        return ms.ToArray();
    }

    public static byte[] CreateBmpBytes(int width, int height, Color color)
    {
        using var bmp = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(color);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Bmp);
        return ms.ToArray();
    }

    public static byte[] CreateEmfBytes(int width = 100, int height = 100)
    {
        using var refBmp = new Bitmap(width, height);
        using var refG = Graphics.FromImage(refBmp);
        var hdc = refG.GetHdc();
        using var ms = new MemoryStream();
        try
        {
            using var metafile = new Metafile(ms, hdc, new Rectangle(0, 0, width, height), MetafileFrameUnit.Pixel);
            using var g = Graphics.FromImage(metafile);
            g.FillRectangle(Brushes.CornflowerBlue, 10, 10, width - 20, height - 20);
        }
        finally
        {
            refG.ReleaseHdc(hdc);
        }

        return ms.ToArray();
    }

    public static byte[] CreateMinimalMp3Bytes(int size = 8192)
    {
        var bytes = new byte[size];
        bytes[0] = (byte)'I';
        bytes[1] = (byte)'D';
        bytes[2] = (byte)'3';
        bytes[3] = 0x03;
        return bytes;
    }

    public static byte[] CreateWavBytes(int payloadSize = 8192)
    {
        var bytes = new byte[44 + payloadSize];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(bytes, 0);
        BitConverter.GetBytes(36 + payloadSize).CopyTo(bytes, 4);
        Encoding.ASCII.GetBytes("WAVEfmt ").CopyTo(bytes, 8);
        BitConverter.GetBytes(16).CopyTo(bytes, 16);
        BitConverter.GetBytes((short)1).CopyTo(bytes, 20);
        BitConverter.GetBytes((short)1).CopyTo(bytes, 22);
        BitConverter.GetBytes(44100).CopyTo(bytes, 24);
        BitConverter.GetBytes(88200).CopyTo(bytes, 28);
        BitConverter.GetBytes((short)2).CopyTo(bytes, 32);
        BitConverter.GetBytes((short)16).CopyTo(bytes, 34);
        Encoding.ASCII.GetBytes("data").CopyTo(bytes, 36);
        BitConverter.GetBytes(payloadSize).CopyTo(bytes, 40);
        return bytes;
    }

    public static byte[] CreateMinimalMp4Bytes(int size = 8192)
    {
        var bytes = new byte[size];
        BitConverter.GetBytes(0x18000000).CopyTo(bytes, 0);
        Encoding.ASCII.GetBytes("ftypisom").CopyTo(bytes, 4);
        return bytes;
    }

    public static byte[] CreateSvgBytes()
        => Encoding.UTF8.GetBytes("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"120\" height=\"120\"><rect width=\"120\" height=\"120\" fill=\"#6366F1\"/></svg>");

    public static void CreateZipDocument(string path, params (string EntryPath, byte[] Content)[] entries)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryPath, content) in entries)
        {
            var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
            using var s = entry.Open();
            s.Write(content, 0, content.Length);
        }
    }

    public static void CreatePdfWithRawJpeg(string path, byte[] jpegBytes, int width, int height, int repeatPages = 1)
    {
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>")
        };

        var pageRefs = new StringBuilder();
        var firstPageObjNum = 4;
        for (var i = 0; i < repeatPages; i++)
        {
            pageRefs.Append($"{firstPageObjNum + i * 2} 0 R ");
        }

        objects.Add(Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [ {pageRefs} ] /Count {repeatPages} >>"));

        var imgHeader = Encoding.ASCII.GetBytes(
            $"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpegBytes.Length} >>\nstream\n");
        var imgFooter = Encoding.ASCII.GetBytes("\nendstream");
        objects.Add([.. imgHeader, .. jpegBytes, .. imgFooter]);

        for (var i = 0; i < repeatPages; i++)
        {
            var contentObjNum = firstPageObjNum + i * 2 + 1;
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Im0 3 0 R >> >> /Contents {contentObjNum} 0 R >>"));

            var streamContent = "q 100 0 0 100 10 10 cm /Im0 Do Q";
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Length {streamContent.Length} >>\nstream\n{streamContent}\nendstream"));
        }

        WritePdfObjects(path, objects);
    }

    public static void CreatePdfWithSmask(string path, int width, int height)
    {
        var rgb = new byte[width * height * 3];
        var alpha = new byte[width * height];
        for (var i = 0; i < width * height; i++)
        {
            rgb[i * 3 + 0] = 220;
            rgb[i * 3 + 1] = 40;
            rgb[i * 3 + 2] = 40;
            alpha[i] = i < (width * height) / 2 ? (byte)0 : (byte)255;
        }

        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [ 5 0 R ] /Count 1 >>"),
            BuildStreamObj($"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceGray /BitsPerComponent 8 /Length {alpha.Length} >>", alpha),
            BuildStreamObj($"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /SMask 3 0 R /Length {rgb.Length} >>", rgb),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Im0 4 0 R >> >> /Contents 6 0 R >>"),
            BuildStreamObj("<< /Length 29 >>", Encoding.ASCII.GetBytes("q 80 0 0 80 10 10 cm /Im0 Do Q"))
        };

        WritePdfObjects(path, objects);
    }

    public static void CreatePdfWithCmykImage(string path, int width, int height)
    {
        var cmyk = new byte[width * height * 4];
        for (var i = 0; i < width * height; i++)
        {
            cmyk[i * 4 + 0] = 0;
            cmyk[i * 4 + 1] = 255;
            cmyk[i * 4 + 2] = 255;
            cmyk[i * 4 + 3] = 0;
        }

        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [ 4 0 R ] /Count 1 >>"),
            BuildStreamObj($"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceCMYK /BitsPerComponent 8 /Length {cmyk.Length} >>", cmyk),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Im0 3 0 R >> >> /Contents 5 0 R >>"),
            BuildStreamObj("<< /Length 29 >>", Encoding.ASCII.GetBytes("q 80 0 0 80 10 10 cm /Im0 Do Q"))
        };

        WritePdfObjects(path, objects);
    }

    public static void CreateEncryptedPdfStub(string path)
    {
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [] /Count 0 >>"),
            Encoding.ASCII.GetBytes("<< /Filter /Standard /V 2 /R 3 /Length 128 /P -4 /O <0000000000000000000000000000000000000000000000000000000000000000> /U <0000000000000000000000000000000000000000000000000000000000000000> >>")
        };
        WritePdfObjects(path, objects, encryptObjNum: 3);
    }

    public static void CreatePdfWithRepeatedBackground(string path, int width, int height, int repeatPages = 4)
    {
        var rgb = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width + x) * 3;
                rgb[idx + 0] = (byte)(215 + (x * 20 / Math.Max(1, width)));
                rgb[idx + 1] = (byte)(200 + (y * 20 / Math.Max(1, height)));
                rgb[idx + 2] = 240;
            }
        }

        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>")
        };

        var pageRefs = new StringBuilder();
        var firstPageObjNum = 4;
        for (var i = 0; i < repeatPages; i++)
        {
            pageRefs.Append($"{firstPageObjNum + i * 2} 0 R ");
        }

        objects.Add(Encoding.ASCII.GetBytes($"<< /Type /Pages /Kids [ {pageRefs} ] /Count {repeatPages} >>"));
        objects.Add(BuildStreamObj(
            $"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Length {rgb.Length} >>",
            rgb));

        for (var i = 0; i < repeatPages; i++)
        {
            var contentObjNum = firstPageObjNum + i * 2 + 1;
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Im0 3 0 R >> >> /Contents {contentObjNum} 0 R >>"));

            var streamContent = "q 200 0 0 200 0 0 cm /Im0 Do Q";
            objects.Add(Encoding.ASCII.GetBytes(
                $"<< /Length {streamContent.Length} >>\nstream\n{streamContent}\nendstream"));
        }

        WritePdfObjects(path, objects);
    }

    public static void CreatePdfWithFullPageDetailedPhoto(string path, int width, int height)
    {
        var rng = new Random(42);
        var rgb = new byte[width * height * 3];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var idx = (y * width + x) * 3;
                var checker = ((x / 4 + y / 4) % 2 == 0) ? 230 : 25;
                rgb[idx + 0] = (byte)Math.Clamp(checker + rng.Next(-20, 20), 0, 255);
                rgb[idx + 1] = (byte)rng.Next(0, 255);
                rgb[idx + 2] = (byte)(255 - checker);
            }
        }

        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [ 4 0 R ] /Count 1 >>"),
            BuildStreamObj(
                $"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Length {rgb.Length} >>",
                rgb),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Im0 3 0 R >> >> /Contents 5 0 R >>"),
            BuildStreamObj("<< /Length 28 >>", Encoding.ASCII.GetBytes("q 200 0 0 200 0 0 cm /Im0 Do Q"))
        };

        WritePdfObjects(path, objects);
    }

    public static void CreatePdfWithFlateImage(string path, int width, int height)
    {
        var rgb = new byte[width * height * 3];
        for (var i = 0; i < width * height; i++)
        {
            rgb[i * 3 + 0] = 30;
            rgb[i * 3 + 1] = 180;
            rgb[i * 3 + 2] = 90;
        }

        byte[] compressed;
        using (var ms = new MemoryStream())
        {
            using (var zlib = new ZLibStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(rgb, 0, rgb.Length);
            }
            compressed = ms.ToArray();
        }

        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [ 4 0 R ] /Count 1 >>"),
            BuildStreamObj(
                $"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /FlateDecode /Length {compressed.Length} >>",
                compressed),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Im0 3 0 R >> >> /Contents 5 0 R >>"),
            BuildStreamObj("<< /Length 29 >>", Encoding.ASCII.GetBytes("q 80 0 0 80 10 10 cm /Im0 Do Q"))
        };

        WritePdfObjects(path, objects);
    }

    public static void CreatePdfWithSmaskAndRawJpegOnSamePage(string path, byte[] jpegBytes, int jpegW, int jpegH)
    {
        const int smaskSize = 60;
        var rgb = new byte[smaskSize * smaskSize * 3];
        var alpha = new byte[smaskSize * smaskSize];
        for (var i = 0; i < smaskSize * smaskSize; i++)
        {
            rgb[i * 3 + 0] = 20;
            rgb[i * 3 + 1] = 140;
            rgb[i * 3 + 2] = 220;
            alpha[i] = i < (smaskSize * smaskSize) / 2 ? (byte)0 : (byte)255;
        }

        var content = "q 60 0 0 60 10 10 cm /Im0 Do Q q 80 0 0 80 80 10 cm /Im1 Do Q";
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [ 6 0 R ] /Count 1 >>"),
            BuildStreamObj($"<< /Type /XObject /Subtype /Image /Width {smaskSize} /Height {smaskSize} /ColorSpace /DeviceGray /BitsPerComponent 8 /Length {alpha.Length} >>", alpha),
            BuildStreamObj($"<< /Type /XObject /Subtype /Image /Width {smaskSize} /Height {smaskSize} /ColorSpace /DeviceRGB /BitsPerComponent 8 /SMask 3 0 R /Length {rgb.Length} >>", rgb),
            BuildStreamObj($"<< /Type /XObject /Subtype /Image /Width {jpegW} /Height {jpegH} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpegBytes.Length} >>", jpegBytes),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Im0 4 0 R /Im1 5 0 R >> >> /Contents 7 0 R >>"),
            BuildStreamObj($"<< /Length {content.Length} >>", Encoding.ASCII.GetBytes(content))
        };

        WritePdfObjects(path, objects);
    }

    public static void CreatePdfWithFormXObjectImage(string path, byte[] jpegBytes, int width, int height)
    {
        var formStream = "q 80 0 0 80 0 0 cm /Im0 Do Q";
        var pageStream = "q 1 0 0 1 10 10 cm /Fm0 Do Q";
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [ 5 0 R ] /Count 1 >>"),
            BuildStreamObj($"<< /Type /XObject /Subtype /Image /Width {width} /Height {height} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length {jpegBytes.Length} >>", jpegBytes),
            BuildStreamObj($"<< /Type /XObject /Subtype /Form /BBox [0 0 100 100] /Resources << /XObject << /Im0 3 0 R >> >> /Length {formStream.Length} >>", Encoding.ASCII.GetBytes(formStream)),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Resources << /XObject << /Fm0 4 0 R >> >> /Contents 6 0 R >>"),
            BuildStreamObj($"<< /Length {pageStream.Length} >>", Encoding.ASCII.GetBytes(pageStream))
        };

        WritePdfObjects(path, objects);
    }

    public static void CreatePdfWithEmbeddedAttachment(string path, string fileName, byte[] payloadBytes)
    {
        var objects = new List<byte[]>
        {
            Encoding.ASCII.GetBytes("<< /Type /Catalog /Pages 2 0 R /Names << /EmbeddedFiles << /Names [ (" + fileName + ") 4 0 R ] >> >> >>"),
            Encoding.ASCII.GetBytes("<< /Type /Pages /Kids [ 3 0 R ] /Count 1 >>"),
            Encoding.ASCII.GetBytes("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] >>"),
            Encoding.ASCII.GetBytes("<< /Type /Filespec /F (" + fileName + ") /UF (" + fileName + ") /EF << /F 5 0 R >> >>"),
            BuildStreamObj($"<< /Type /EmbeddedFile /Length {payloadBytes.Length} >>", payloadBytes)
        };

        WritePdfObjects(path, objects);
    }

    private static byte[] BuildStreamObj(string dict, byte[] streamBytes)
    {
        var head = Encoding.ASCII.GetBytes($"{dict}\nstream\n");
        var tail = Encoding.ASCII.GetBytes("\nendstream");
        return [.. head, .. streamBytes, .. tail];
    }

    private static void WritePdfObjects(string path, List<byte[]> objects, int? encryptObjNum = null)
    {
        using var ms = new MemoryStream();
        ms.Write(Encoding.ASCII.GetBytes("%PDF-1.4\n"));

        var offsets = new List<long>(objects.Count);
        for (var i = 0; i < objects.Count; i++)
        {
            offsets.Add(ms.Position);
            ms.Write(Encoding.ASCII.GetBytes($"{i + 1} 0 obj\n"));
            ms.Write(objects[i]);
            ms.Write(Encoding.ASCII.GetBytes("\nendobj\n"));
        }

        var xrefPos = ms.Position;
        ms.Write(Encoding.ASCII.GetBytes($"xref\n0 {objects.Count + 1}\n"));
        ms.Write(Encoding.ASCII.GetBytes("0000000000 65535 f \n"));
        foreach (var off in offsets)
        {
            ms.Write(Encoding.ASCII.GetBytes($"{off:D10} 00000 n \n"));
        }

        var encryptPart = encryptObjNum.HasValue ? $" /Encrypt {encryptObjNum.Value} 0 R /ID [<01> <01>]" : string.Empty;
        ms.Write(Encoding.ASCII.GetBytes(
            $"trailer\n<< /Size {objects.Count + 1} /Root 1 0 R{encryptPart} >>\nstartxref\n{xrefPos}\n%%EOF"));

        File.WriteAllBytes(path, ms.ToArray());
    }
}
