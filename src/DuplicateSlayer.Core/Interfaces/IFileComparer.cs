using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Core.Interfaces;

/// <summary>
/// Performs detailed hashing, visual/acoustic analysis, or semantic comparisons to organize matching files into duplicate groups.
/// </summary>
public interface IFileComparer
{
    /// <summary>
    /// Compares a collection of candidate files based on profile configuration and groups identical or similar files together.
    /// </summary>
    /// <param name="files">The collection of candidate scanned files to compare.</param>
    /// <param name="profile">The scan profile configuring algorithms, thresholds, and comparison modes.</param>
    /// <param name="progress">An optional progress reporter for monitoring hashing and comparison stages.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous comparison operation, yielding discovered duplicate groups.</returns>
    Task<IEnumerable<DuplicateGroup>> CompareAsync(
        IEnumerable<ScannedFile> files,
        ScanProfile profile,
        IProgress<ScanProgress>? progress,
        CancellationToken ct);
}
