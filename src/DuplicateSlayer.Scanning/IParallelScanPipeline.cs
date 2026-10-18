using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Defines the multi-stage scanning pipeline coordinating file discovery, size filtering,
/// partial hashing, and full hashing to identify duplicate files efficiently.
/// </summary>
public interface IParallelScanPipeline
{
    /// <summary>
    /// Executes the multi-phase duplicate scanning pipeline across configured search targets.
    /// </summary>
    /// <param name="profile">The scan profile containing target folders, filters, and hashing options.</param>
    /// <param name="progress">An optional progress reporter for monitoring individual phases in real-time.</param>
    /// <param name="ct">A cancellation token to observe.</param>
    /// <returns>A read-only collection of <see cref="DuplicateGroup"/> instances ordered by reclaimable disk space.</returns>
    Task<IReadOnlyList<DuplicateGroup>> ExecutePipelineAsync(
        ScanProfile profile,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default);
}
