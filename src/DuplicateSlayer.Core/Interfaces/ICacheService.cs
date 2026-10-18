namespace DuplicateSlayer.Core.Interfaces;

/// <summary>
/// Provides caching mechanisms for computed file hashes to accelerate subsequent scan operations.
/// </summary>
public interface ICacheService
{
    /// <summary>
    /// Retrieves a cached hash for the specified file if the file size and modification timestamp match the cached entry.
    /// </summary>
    /// <param name="filePath">The absolute path to the file.</param>
    /// <param name="fileSize">The current size of the file in bytes.</param>
    /// <param name="modifiedDate">The current modification timestamp of the file.</param>
    /// <returns>A task returning the cached hash string if valid and found; otherwise, null.</returns>
    Task<string?> GetHashAsync(string filePath, long fileSize, DateTime modifiedDate);

    /// <summary>
    /// Stores or updates a calculated hash in the cache for a given file with its size and modification timestamp.
    /// </summary>
    /// <param name="filePath">The absolute path to the file.</param>
    /// <param name="fileSize">The size of the file in bytes.</param>
    /// <param name="modifiedDate">The modification timestamp of the file.</param>
    /// <param name="hash">The calculated hash value to associate with the file.</param>
    /// <returns>A task representing the asynchronous cache set operation.</returns>
    Task SetHashAsync(string filePath, long fileSize, DateTime modifiedDate, string hash);

    /// <summary>
    /// Purges all entries from the hash cache.
    /// </summary>
    /// <returns>A task representing the asynchronous cache clearing operation.</returns>
    Task ClearCacheAsync();
}
