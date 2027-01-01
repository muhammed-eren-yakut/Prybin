using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Prybin.Core.Services;

public sealed class ThumbnailService : IDisposable
{
    private const int MaxThumbSize = 160;
    private readonly string _sessionDir;

    public ThumbnailService()
    {
        CleanupStaleSessions();
        _sessionDir = Path.Combine(Path.GetTempPath(), "Prybin", $"sess_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_sessionDir);
    }

    public void ClearSessionFiles()
    {
        try
        {
            if (!Directory.Exists(_sessionDir))
            {
                return;
            }

            foreach (var file in Directory.EnumerateFiles(_sessionDir))
            {
                try { File.Delete(file); } catch { }
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    private static void CleanupStaleSessions()
    {
        try
        {
            var root = Path.Combine(Path.GetTempPath(), "Prybin");
            if (!Directory.Exists(root))
            {
                return;
            }

            var threshold = DateTime.UtcNow.AddHours(-12);
            foreach (var dir in Directory.EnumerateDirectories(root, "sess_*"))
            {
                try
                {
                    if (Directory.GetCreationTimeUtc(dir) < threshold)
                    {
                        Directory.Delete(dir, recursive: true);
                    }
                }
                catch
                {
                    // Ignore in-use session folders
                }
            }
        }
        catch
        {
            // Ignore cleanup errors
        }
    }

    public (string? PreviewPath, int Width, int Height) TryCreateThumbnail(Stream imageStream, string itemId, string extension)
    {
        try
        {
            if (extension is ".emf" or ".wmf")
            {
                var pngBytes = EmfConverter.ConvertToPngBytes(imageStream, 512);
                using var ms = new MemoryStream(pngBytes);
                return CreateFromRasterStream(ms, itemId);
            }

            if (extension is ".svg")
            {
                return (null, 0, 0);
            }

            return CreateFromRasterStream(imageStream, itemId);
        }
        catch
        {
            return (null, 0, 0);
        }
    }

    private (string? PreviewPath, int Width, int Height) CreateFromRasterStream(Stream rasterStream, string itemId)
    {
        using var src = Image.FromStream(rasterStream, useEmbeddedColorManagement: true, validateImageData: false);
        var origW = src.Width;
        var origH = src.Height;

        var scale = Math.Min(1.0, Math.Min((double)MaxThumbSize / Math.Max(1, origW), (double)MaxThumbSize / Math.Max(1, origH)));
        var thumbW = Math.Max(1, (int)Math.Round(origW * scale));
        var thumbH = Math.Max(1, (int)Math.Round(origH * scale));

        using var thumb = new Bitmap(thumbW, thumbH, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(thumb))
        {
            g.Clear(Color.Transparent);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.DrawImage(src, new Rectangle(0, 0, thumbW, thumbH));
        }

        var path = Path.Combine(_sessionDir, $"{itemId}.png");
        thumb.Save(path, ImageFormat.Png);
        return (path, origW, origH);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(_sessionDir))
            {
                Directory.Delete(_sessionDir, recursive: true);
            }
        }
        catch
        {
            // Ignore cleanup errors on shutdown
        }
    }
}
