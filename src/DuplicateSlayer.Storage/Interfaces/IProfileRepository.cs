using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Storage.Interfaces;

/// <summary>
/// Repository contract for saving, loading, and deleting <see cref="ScanProfile"/> configurations.
/// </summary>
public interface IProfileRepository
{
    /// <summary>
    /// Retrieves all saved scan profiles ordered alphabetically by name.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A read-only list of deserialized <see cref="ScanProfile"/> instances.</returns>
    Task<IReadOnlyList<ScanProfile>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a single scan profile by its unique identifier.
    /// </summary>
    /// <param name="id">The profile identifier.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>The deserialized <see cref="ScanProfile"/> if found; otherwise, null.</returns>
    Task<ScanProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a scan profile matching the given friendly name.
    /// </summary>
    /// <param name="name">The name to query.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>The deserialized <see cref="ScanProfile"/> if found; otherwise, null.</returns>
    Task<ScanProfile?> GetByNameAsync(string name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves or updates a scan profile in persistent storage.
    /// </summary>
    /// <param name="profile">The scan profile instance to persist.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the save operation.</returns>
    Task SaveAsync(ScanProfile profile, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a scan profile by its unique identifier.
    /// </summary>
    /// <param name="id">The identifier of the profile to remove.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the deletion operation.</returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks whether a profile with the specified name already exists.
    /// </summary>
    /// <param name="name">The profile name to check.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>True if a profile with the name exists; otherwise, false.</returns>
    Task<bool> ExistsAsync(string name, CancellationToken cancellationToken = default);
}
