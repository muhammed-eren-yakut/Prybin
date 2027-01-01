using System.Security.Cryptography;
using Prybin.Core.Models;

namespace Prybin.Core.Services;

public static class DeduplicationService
{
    public static string ComputeSha256Hex(ReadOnlySpan<byte> data)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(data, hash);
        return Convert.ToHexStringLower(hash);
    }

    public static async Task<string> ComputeSha256HexAsync(Stream stream, CancellationToken ct = default)
    {
        var hash = await SHA256.HashDataAsync(stream, ct).ConfigureAwait(false);
        return Convert.ToHexStringLower(hash);
    }

    public static void MarkDuplicates(IReadOnlyList<MediaItem> items)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.Sha256Hash))
            {
                item.IsDuplicate = false;
                continue;
            }

            item.IsDuplicate = !seen.Add(item.Sha256Hash);
        }
    }
}
