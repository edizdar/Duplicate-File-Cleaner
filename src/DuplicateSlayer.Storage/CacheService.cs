using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Storage.Entities;
using DuplicateSlayer.Storage.Interfaces;

namespace DuplicateSlayer.Storage;

/// <summary>
/// Implements persistent file hash caching using SQLite to accelerate repeat scan operations.
/// </summary>
public class CacheService : ICacheService
{
    private readonly IAppDatabase _database;
    private readonly ILogger<CacheService> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="CacheService"/> class.
    /// </summary>
    /// <param name="database">The application database provider.</param>
    /// <param name="logger">Optional logger for cache operations diagnostics.</param>
    public CacheService(IAppDatabase database, ILogger<CacheService>? logger = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? NullLogger<CacheService>.Instance;
    }

    /// <inheritdoc/>
    public Task<string?> GetHashAsync(string filePath, long fileSize, DateTime modifiedDate)
    {
        return GetHashAsync(filePath, fileSize, modifiedDate, "SHA256", CancellationToken.None);
    }

    /// <summary>
    /// Retrieves a cached hash for the specified file matching path, size, modification timestamp, and algorithm.
    /// </summary>
    /// <param name="filePath">The absolute file path.</param>
    /// <param name="fileSize">The file size in bytes.</param>
    /// <param name="modifiedDate">The last modified timestamp of the file.</param>
    /// <param name="hashAlgorithm">The hash algorithm name (e.g. SHA256, XxHash3).</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>The cached hash string if valid and found; otherwise, null.</returns>
    public async Task<string?> GetHashAsync(
        string filePath,
        long fileSize,
        DateTime modifiedDate,
        string hashAlgorithm = "SHA256",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return null;
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            // Fetch candidate entries matching the indexed FilePath
            var candidates = await _database.Connection.Table<CachedFileHash>()
                .Where(c => c.FilePath == filePath)
                .ToListAsync()
                .ConfigureAwait(false);

            foreach (var entry in candidates)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                // Check algorithm match (case-insensitive)
                if (!string.Equals(entry.HashAlgorithm, hashAlgorithm, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Check exact file size match
                if (entry.FileSize != fileSize)
                {
                    continue;
                }

                // Check modification timestamp with 1-second tolerance for filesystem rounding
                if (Math.Abs((entry.ModifiedDate - modifiedDate).TotalSeconds) <= 1.0)
                {
                    _logger.LogTrace("Cache hit for file {Path} [{Algorithm}]", filePath, hashAlgorithm);
                    return entry.Hash;
                }
            }

            _logger.LogTrace("Cache miss for file {Path} [{Algorithm}]", filePath, hashAlgorithm);
            return null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to query hash cache for {Path}", filePath);
            return null;
        }
    }

    /// <inheritdoc/>
    public Task SetHashAsync(string filePath, long fileSize, DateTime modifiedDate, string hash)
    {
        return SetHashAsync(filePath, fileSize, modifiedDate, hash, "SHA256", CancellationToken.None);
    }

    /// <summary>
    /// Stores or updates a calculated hash in the cache for the specified file and algorithm (upsert).
    /// </summary>
    /// <param name="filePath">The absolute file path.</param>
    /// <param name="fileSize">The file size in bytes.</param>
    /// <param name="modifiedDate">The last modified timestamp of the file.</param>
    /// <param name="hash">The calculated hash string.</param>
    /// <param name="hashAlgorithm">The hash algorithm name (e.g. SHA256, XxHash3).</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    public async Task SetHashAsync(
        string filePath,
        long fileSize,
        DateTime modifiedDate,
        string hash,
        string hashAlgorithm = "SHA256",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(filePath) || string.IsNullOrWhiteSpace(hash))
        {
            return;
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            // Check if entry already exists for this path and algorithm
            var existing = await _database.Connection.Table<CachedFileHash>()
                .Where(c => c.FilePath == filePath && c.HashAlgorithm == hashAlgorithm)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);

            if (existing != null)
            {
                existing.FileSize = fileSize;
                existing.ModifiedDate = modifiedDate;
                existing.Hash = hash;
                existing.CachedDate = DateTime.UtcNow;

                await _database.Connection.UpdateAsync(existing).ConfigureAwait(false);
                _logger.LogTrace("Updated cached hash for {Path} [{Algorithm}]", filePath, hashAlgorithm);
            }
            else
            {
                var newEntry = new CachedFileHash
                {
                    FilePath = filePath,
                    FileSize = fileSize,
                    ModifiedDate = modifiedDate,
                    Hash = hash,
                    HashAlgorithm = hashAlgorithm,
                    CachedDate = DateTime.UtcNow
                };

                await _database.Connection.InsertAsync(newEntry).ConfigureAwait(false);
                _logger.LogTrace("Cached new hash for {Path} [{Algorithm}]", filePath, hashAlgorithm);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist cached hash for {Path}", filePath);
        }
    }

    /// <inheritdoc/>
    public async Task ClearCacheAsync()
    {
        try
        {
            await _database.InitializeAsync().ConfigureAwait(false);

            int deletedCount = await _database.Connection.DeleteAllAsync<CachedFileHash>().ConfigureAwait(false);
            _logger.LogInformation("Cleared all {Count} entries from the hash cache table", deletedCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear hash cache");
            throw;
        }
    }

    /// <summary>
    /// Retrieves current hash cache metrics, including total recorded entries and physical database file size.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A tuple containing total cached entries and database file size in bytes.</returns>
    public async Task<(int TotalEntries, long DatabaseSizeBytes)> GetCacheStatsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int totalEntries = await _database.Connection.Table<CachedFileHash>()
                .CountAsync()
                .ConfigureAwait(false);

            long dbSizeBytes = await _database.GetDatabaseSizeBytesAsync().ConfigureAwait(false);

            return (totalEntries, dbSizeBytes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve cache statistics");
            return (0, 0L);
        }
    }
}
