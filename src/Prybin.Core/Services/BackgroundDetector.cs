using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace Prybin.Core.Services;

public static class BackgroundDetector
{
    public const double MinPageCoverageRatio = 0.80;
    private const int SampleSize = 64;

    /// <summary>
    /// Detects low-detail / solid / gradient presentation backgrounds that cover most of a page,
    /// while preserving detailed full-page photographs.
    /// </summary>
    public static bool AnalyzeIsLikelyBackground(byte[] imageBytes, double pageCoverageRatio)
    {
        if (pageCoverageRatio < MinPageCoverageRatio || imageBytes.Length == 0)
        {
            return false;
        }

        try
        {
            using var ms = new MemoryStream(imageBytes);
            using var src = Image.FromStream(ms, useEmbeddedColorManagement: true, validateImageData: false);
            using var sample = new Bitmap(SampleSize, SampleSize, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(sample))
            {
                g.InterpolationMode = InterpolationMode.Bilinear;
                g.DrawImage(src, new Rectangle(0, 0, SampleSize, SampleSize));
            }

            return AnalyzeBitmapPixels(sample);
        }
        catch
        {
            return false;
        }
    }

    private static unsafe bool AnalyzeBitmapPixels(Bitmap bmp)
    {
        var rect = new Rectangle(0, 0, SampleSize, SampleSize);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            var basePtr = (byte*)data.Scan0;
            var stride = data.Stride;

            // 4-bit quantized RGB histogram (16x16x16 = 4096 buckets)
            var buckets = new int[4096];
            long edgeSum = 0;
            long edgeCount = 0;

            for (var y = 0; y < SampleSize; y++)
            {
                var row = basePtr + (y * stride);
                for (var x = 0; x < SampleSize; x++)
                {
                    var b = row[x * 4 + 0];
                    var g = row[x * 4 + 1];
                    var r = row[x * 4 + 2];

                    var bucket = ((r >> 4) << 8) | ((g >> 4) << 4) | (b >> 4);
                    buckets[bucket]++;

                    if (x + 1 < SampleSize)
                    {
                        var nb = row[(x + 1) * 4 + 0];
                        var ng = row[(x + 1) * 4 + 1];
                        var nr = row[(x + 1) * 4 + 2];
                        edgeSum += (Math.Abs(r - nr) + Math.Abs(g - ng) + Math.Abs(b - nb)) / 3;
                        edgeCount++;
                    }

                    if (y + 1 < SampleSize)
                    {
                        var nextRow = basePtr + ((y + 1) * stride);
                        var nb = nextRow[x * 4 + 0];
                        var ng = nextRow[x * 4 + 1];
                        var nr = nextRow[x * 4 + 2];
                        edgeSum += (Math.Abs(r - nr) + Math.Abs(g - ng) + Math.Abs(b - nb)) / 3;
                        edgeCount++;
                    }
                }
            }

            var avgEdgeEnergy = edgeCount > 0 ? (double)edgeSum / edgeCount : 0.0;
            if (avgEdgeEnergy < 12.0)
            {
                return true;
            }

            Array.Sort(buckets);
            var top4Pixels = buckets[^1] + buckets[^2] + buckets[^3] + buckets[^4];
            var top4Ratio = (double)top4Pixels / (SampleSize * SampleSize);

            return avgEdgeEnergy < 22.0 && top4Ratio > 0.78;
        }
        finally
        {
            bmp.UnlockBits(data);
        }
    }
}
