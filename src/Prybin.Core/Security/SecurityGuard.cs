using System.Text;

namespace Prybin.Core.Security;

public static class SecurityGuard
{
    public const long MaxZipEntryUncompressedBytes = 256L * 1024 * 1024; // 256 MB
    public const long MaxZipTotalUncompressedBytes = 1024L * 1024 * 1024; // 1 GB
    public const int MaxZipEntryCount = 5000;
    public const double MaxSuspiciousCompressionRatio = 100.0;
    public const long SuspiciousRatioMinUncompressedBytes = 50L * 1024 * 1024; // 50 MB
    public const int MaxFileNameLength = 100;
    public const int MaxOutputFolderBaseLength = 80;

    private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    private static readonly HashSet<char> InvalidFileChars = [.. Path.GetInvalidFileNameChars(), '\\', '/', ':', '*', '?', '"', '<', '>', '|'];

    /// <summary>
    /// Strips directory traversal segments (Zip Slip), invalid Windows characters, and reserved device names.
    /// </summary>
    public static string SanitizeFileName(string? rawName, string fallbackBase = "media", string fallbackExt = ".bin")
    {
        var fileNameOnly = Path.GetFileName((rawName ?? string.Empty).Replace('\\', '/'));
        if (string.IsNullOrWhiteSpace(fileNameOnly))
        {
            return $"{fallbackBase}{fallbackExt}";
        }

        var ext = Path.GetExtension(fileNameOnly);
        var baseName = Path.GetFileNameWithoutExtension(fileNameOnly);

        var cleanedBase = CleanSegment(baseName);
        if (string.IsNullOrWhiteSpace(cleanedBase))
        {
            cleanedBase = fallbackBase;
        }

        if (ReservedWindowsNames.Contains(cleanedBase))
        {
            cleanedBase = $"_{cleanedBase}";
        }

        var cleanedExt = CleanExtension(ext);
        if (string.IsNullOrEmpty(cleanedExt) && !string.IsNullOrEmpty(fallbackExt))
        {
            cleanedExt = fallbackExt;
        }

        var maxBaseLen = Math.Max(8, MaxFileNameLength - cleanedExt.Length);
        if (cleanedBase.Length > maxBaseLen)
        {
            cleanedBase = cleanedBase[..maxBaseLen].TrimEnd('.', ' ');
        }

        return $"{cleanedBase}{cleanedExt}";
    }

    public static string BuildSafeOutputDirectory(string sourceFilePath, string suffix = "_prybin")
    {
        var parentDir = Path.GetDirectoryName(sourceFilePath);
        if (string.IsNullOrWhiteSpace(parentDir))
        {
            parentDir = Environment.CurrentDirectory;
        }

        var rawBase = Path.GetFileNameWithoutExtension(sourceFilePath);
        var safeBase = CleanSegment(rawBase);
        if (string.IsNullOrWhiteSpace(safeBase))
        {
            safeBase = "extracted";
        }

        if (ReservedWindowsNames.Contains(safeBase))
        {
            safeBase = $"_{safeBase}";
        }

        if (safeBase.Length > MaxOutputFolderBaseLength)
        {
            safeBase = safeBase[..MaxOutputFolderBaseLength].TrimEnd('.', ' ');
        }

        var safeSuffix = CleanSegment(suffix);
        return Path.Combine(parentDir, $"{safeBase}{safeSuffix}");
    }

    public static string ResolveUniquePath(string directory, string sanitizedFileName, ISet<string> usedNames)
    {
        var candidate = sanitizedFileName;
        if (usedNames.Add(candidate))
        {
            return Path.Combine(directory, candidate);
        }

        var baseName = Path.GetFileNameWithoutExtension(sanitizedFileName);
        var ext = Path.GetExtension(sanitizedFileName);

        for (var i = 1; i < 100_000; i++)
        {
            var numbered = $"{i:D2}_{baseName}{ext}";
            if (numbered.Length > MaxFileNameLength)
            {
                var prefix = $"{i:D2}_";
                var allowedBase = Math.Max(4, MaxFileNameLength - prefix.Length - ext.Length);
                var trimmedBase = baseName.Length > allowedBase ? baseName[..allowedBase] : baseName;
                numbered = $"{prefix}{trimmedBase}{ext}";
            }

            if (usedNames.Add(numbered))
            {
                return Path.Combine(directory, numbered);
            }
        }

        var guidName = $"{Guid.NewGuid():N}{ext}";
        usedNames.Add(guidName);
        return Path.Combine(directory, guidName);
    }

    public static bool IsZipEntrySafe(long compressedBytes, long uncompressedBytes, int currentEntryCount, long cumulativeUncompressedBytes, out string? reason)
    {
        if (currentEntryCount > MaxZipEntryCount)
        {
            reason = $"Archive exceeds maximum entry count ({MaxZipEntryCount}).";
            return false;
        }

        if (uncompressedBytes > MaxZipEntryUncompressedBytes)
        {
            reason = $"Entry exceeds maximum uncompressed size ({MaxZipEntryUncompressedBytes / (1024 * 1024)} MB).";
            return false;
        }

        if (cumulativeUncompressedBytes + uncompressedBytes > MaxZipTotalUncompressedBytes)
        {
            reason = $"Archive exceeds total uncompressed size limit ({MaxZipTotalUncompressedBytes / (1024 * 1024)} MB).";
            return false;
        }

        if (uncompressedBytes > SuspiciousRatioMinUncompressedBytes)
        {
            var effectiveCompressed = Math.Max(1L, compressedBytes);
            var ratio = (double)uncompressedBytes / effectiveCompressed;
            if (ratio > MaxSuspiciousCompressionRatio)
            {
                reason = $"Suspicious compression ratio ({ratio:F1}x) detected.";
                return false;
            }
        }

        reason = null;
        return true;
    }

    private static string CleanSegment(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            sb.Append(InvalidFileChars.Contains(ch) || char.IsControl(ch) ? '_' : ch);
        }

        return sb.ToString().Trim().TrimEnd('.');
    }

    private static string CleanExtension(string ext)
    {
        if (string.IsNullOrWhiteSpace(ext))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(ext.Length);
        foreach (var ch in ext)
        {
            if (ch == '.' || char.IsLetterOrDigit(ch) || ch == '_' || ch == '-')
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
        }

        var result = sb.ToString();
        return result.StartsWith('.') && result.Length > 1 ? result : string.Empty;
    }
}
