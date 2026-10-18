using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Storage.Interfaces;

/// <summary>
/// Repository contract for persistent scan history operations, extending <see cref="IScanHistoryService"/>.
/// </summary>
public interface IScanHistoryRepository : IScanHistoryService
{
    /// <summary>
    /// Retrieves a single historical scan result by its unique identifier.
    /// </summary>
    /// <param name="scanId">The scan session identifier.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>The scan result model if found; otherwise, null.</returns>
    Task<ScanResult?> GetByIdAsync(Guid scanId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all historical scan records from the database.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the clearing operation.</returns>
    Task ClearHistoryAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the total count of recorded historical scan runs.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>The total number of history records.</returns>
    Task<int> GetCountAsync(CancellationToken cancellationToken = default);
}
