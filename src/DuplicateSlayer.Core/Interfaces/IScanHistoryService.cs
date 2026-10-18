using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Core.Interfaces;

/// <summary>
/// Manages persistent storage, retrieval, and removal of historical duplicate scan results.
/// </summary>
public interface IScanHistoryService
{
    /// <summary>
    /// Persists a scan result record to the history store.
    /// </summary>
    /// <param name="result">The scan result to save.</param>
    /// <returns>A task representing the asynchronous save operation.</returns>
    Task SaveScanResultAsync(ScanResult result);

    /// <summary>
    /// Retrieves historical scan results ordered by execution date descending.
    /// </summary>
    /// <param name="limit">The maximum number of history records to return. Defaults to 50.</param>
    /// <returns>A task representing the asynchronous retrieval operation, returning a collection of past scan results.</returns>
    Task<IEnumerable<ScanResult>> GetHistoryAsync(int limit = 50);

    /// <summary>
    /// Deletes a specific historical scan result from the persistent history store.
    /// </summary>
    /// <param name="scanId">The unique identifier of the scan result to remove.</param>
    /// <returns>A task representing the asynchronous deletion operation.</returns>
    Task DeleteHistoryAsync(Guid scanId);
}
