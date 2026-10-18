using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Defines capabilities for detecting synchronized local cloud storage folders (OneDrive, Google Drive, Dropbox, etc.)
/// and delegating duplicate scanning across detected cloud targets.
/// </summary>
public interface ICloudScanner
{
    /// <summary>
    /// Detects locally synchronized cloud storage folders present on the host system.
    /// </summary>
    /// <returns>A collection of tuples indicating the cloud provider name and directory path.</returns>
    IReadOnlyList<(string Provider, string Path)> DetectCloudFolders();

    /// <summary>
    /// Scans a specific cloud directory for duplicate candidate files.
    /// </summary>
    /// <param name="provider">The cloud provider name (e.g. "OneDrive", "Google Drive").</param>
    /// <param name="path">The local filesystem path corresponding to the synchronized folder.</param>
    /// <param name="baseProfile">An optional base scan profile to inherit criteria from.</param>
    /// <param name="progress">An optional progress reporter.</param>
    /// <param name="ct">A cancellation token to observe.</param>
    /// <returns>Enumeration of discovered files in the cloud folder.</returns>
    Task<IEnumerable<ScannedFile>> ScanCloudFolderAsync(
        string provider,
        string path,
        ScanProfile? baseProfile = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default);

    /// <summary>
    /// Scans all detected cloud folders concurrently or sequentially.
    /// </summary>
    /// <param name="baseProfile">An optional base scan profile.</param>
    /// <param name="progress">An optional progress reporter.</param>
    /// <param name="ct">A cancellation token to observe.</param>
    /// <returns>Aggregated collection of scanned files across all detected cloud sync folders.</returns>
    Task<IEnumerable<ScannedFile>> ScanAllDetectedCloudFoldersAsync(
        ScanProfile? baseProfile = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default);
}
