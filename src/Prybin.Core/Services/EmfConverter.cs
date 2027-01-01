using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Prybin.Core.Services;

public static class EmfConverter
{
    public static byte[] ConvertToPngBytes(Stream emfOrWmfStream, int maxDimension = 4096)
    {
        using var metafile = new Metafile(emfOrWmfStream);
        var width = Math.Max(1, metafile.Width);
        var height = Math.Max(1, metafile.Height);

        if (width > maxDimension || height > maxDimension)
        {
            var scale = Math.Min((double)maxDimension / width, (double)maxDimension / height);
            width = Math.Max(1, (int)Math.Round(width * scale));
            height = Math.Max(1, (int)Math.Round(height * scale));
        }

        using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.Clear(Color.Transparent);
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.SmoothingMode = SmoothingMode.HighQuality;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            graphics.DrawImage(metafile, new Rectangle(0, 0, width, height));
        }

        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }
}
