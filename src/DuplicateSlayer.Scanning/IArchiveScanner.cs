using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Defines capabilities for scanning inside compressed archives and enumerating contained entries without extraction.
/// </summary>
public interface IArchiveScanner
{
    /// <summary>
    /// Determines whether the specified file path or extension represents a recognized archive format.
    /// </summary>
    /// <param name="filePath">The file path or file name to evaluate.</param>
    /// <returns><c>true</c> if the file extension is a recognized archive; otherwise, <c>false</c>.</returns>
    bool IsArchiveFile(string filePath);

    /// <summary>
    /// Scans the contents of an archive file, extracting metadata for all contained entries without extracting payloads to disk.
    /// </summary>
    /// <param name="archivePath">The absolute path to the archive file.</param>
    /// <param name="profile">Optional scan profile for applying extension, size, and date filters to entries.</param>
    /// <param name="ct">A cancellation token to observe.</param>
    /// <returns>A collection of <see cref="ScannedFile"/> instances representing files within the archive.</returns>
    Task<IEnumerable<ScannedFile>> ScanArchiveAsync(
        string archivePath,
        ScanProfile? profile = null,
        CancellationToken ct = default);

    /// <summary>
    /// Scans multiple archives concurrently and aggregates all candidate entries.
    /// </summary>
    /// <param name="archivePaths">Collection of archive file paths.</param>
    /// <param name="profile">Optional scan profile for filtering entries.</param>
    /// <param name="progress">Optional progress reporter.</param>
    /// <param name="ct">A cancellation token to observe.</param>
    /// <returns>An aggregated collection of <see cref="ScannedFile"/> instances.</returns>
    Task<IEnumerable<ScannedFile>> ScanArchivesAsync(
        IEnumerable<string> archivePaths,
        ScanProfile? profile = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default);
}
