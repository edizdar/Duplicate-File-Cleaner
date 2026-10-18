using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Core.Interfaces;

/// <summary>
/// Provides capabilities to discover, filter, and enumerate candidate files on storage volumes according to a scan profile.
/// </summary>
public interface IFileScanner
{
    /// <summary>
    /// Scans the search paths specified in the profile, extracting preliminary file attributes and filtering candidate files.
    /// </summary>
    /// <param name="profile">The scan profile containing search paths, exclusions, and filtering constraints.</param>
    /// <param name="progress">An optional progress reporter for real-time progress updates.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous scan operation, yielding enumerated files.</returns>
    Task<IEnumerable<ScannedFile>> ScanAsync(ScanProfile profile, IProgress<ScanProgress>? progress, CancellationToken ct);
}
