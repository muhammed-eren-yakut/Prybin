namespace Prybin.Core.Models;

public enum DocumentWarningKind
{
    Encrypted,
    Corrupted,
    UnsupportedFormat,
    ZipBombSuspected,
    ReadError
}

public sealed record DocumentWarning(
    string FilePath,
    DocumentWarningKind Kind,
    string Message);

public sealed record ScanProgress(
    string CurrentFile,
    int ProcessedFiles,
    int TotalFiles,
    int DiscoveredItems);
