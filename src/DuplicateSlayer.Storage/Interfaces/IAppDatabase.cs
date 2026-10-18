using SQLite;

namespace DuplicateSlayer.Storage.Interfaces;

/// <summary>
/// Defines database lifecycle management and connection provisioning for DuplicateSlayer SQLite storage.
/// </summary>
public interface IAppDatabase
{
    /// <summary>
    /// Gets the asynchronous SQLite connection instance.
    /// </summary>
    SQLiteAsyncConnection Connection { get; }

    /// <summary>
    /// Gets the absolute physical file path to the underlying SQLite database file.
    /// </summary>
    string DatabasePath { get; }

    /// <summary>
    /// Initializes the database by verifying schema integrity and creating all required tables and indexes.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the initialization operation.</returns>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Closes the active database connection and releases resources.
    /// </summary>
    /// <returns>A task representing the close operation.</returns>
    Task CloseAsync();

    /// <summary>
    /// Reclaims unused disk space from the SQLite database file using VACUUM.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the vacuum operation.</returns>
    Task VacuumAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Calculates and returns the current size of the SQLite database file in bytes.
    /// </summary>
    /// <returns>The total size in bytes.</returns>
    Task<long> GetDatabaseSizeBytesAsync();
}
