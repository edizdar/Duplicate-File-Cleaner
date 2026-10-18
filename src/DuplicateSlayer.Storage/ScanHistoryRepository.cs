using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Models;
using DuplicateSlayer.Storage.Entities;
using DuplicateSlayer.Storage.Interfaces;

namespace DuplicateSlayer.Storage;

/// <summary>
/// Repository managing persistent historical scan execution metrics and summary outcomes.
/// Implements both <see cref="DuplicateSlayer.Core.Interfaces.IScanHistoryService"/> and <see cref="IScanHistoryRepository"/>.
/// </summary>
public class ScanHistoryRepository : IScanHistoryRepository
{
    private readonly IAppDatabase _database;
    private readonly ILogger<ScanHistoryRepository> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanHistoryRepository"/> class.
    /// </summary>
    /// <param name="database">The application database provider.</param>
    /// <param name="logger">Optional logger for scan history diagnostics.</param>
    public ScanHistoryRepository(IAppDatabase database, ILogger<ScanHistoryRepository>? logger = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? NullLogger<ScanHistoryRepository>.Instance;
    }

    /// <inheritdoc/>
    public async Task SaveScanResultAsync(ScanResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        try
        {
            await _database.InitializeAsync().ConfigureAwait(false);

            var entity = ToEntity(result);

            // Upsert: check if record already exists
            var existing = await _database.Connection.FindAsync<ScanHistoryEntity>(entity.Id).ConfigureAwait(false);
            if (existing != null)
            {
                await _database.Connection.UpdateAsync(entity).ConfigureAwait(false);
                _logger.LogInformation("Updated scan history record {Id}", entity.Id);
            }
            else
            {
                await _database.Connection.InsertAsync(entity).ConfigureAwait(false);
                _logger.LogInformation("Inserted new scan history record {Id}", entity.Id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist scan result with Id {Id}", result.Id);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScanResult>> GetHistoryAsync(int limit = 50)
    {
        try
        {
            await _database.InitializeAsync().ConfigureAwait(false);

            int safeLimit = Math.Max(1, Math.Min(limit, 500));

            var entities = await _database.Connection.Table<ScanHistoryEntity>()
                .OrderByDescending(h => h.StartTime)
                .Take(safeLimit)
                .ToListAsync()
                .ConfigureAwait(false);

            return entities.Select(ToModel).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve scan history (limit: {Limit})", limit);
            return Enumerable.Empty<ScanResult>();
        }
    }

    /// <inheritdoc/>
    public async Task<ScanResult?> GetByIdAsync(Guid scanId, CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var entity = await _database.Connection.FindAsync<ScanHistoryEntity>(scanId).ConfigureAwait(false);
            return entity != null ? ToModel(entity) : null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve scan history record with Id {Id}", scanId);
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task DeleteHistoryAsync(Guid scanId)
    {
        try
        {
            await _database.InitializeAsync().ConfigureAwait(false);

            int rows = await _database.Connection.DeleteAsync<ScanHistoryEntity>(scanId).ConfigureAwait(false);
            _logger.LogInformation("Deleted scan history record {Id} (rows affected: {Rows})", scanId, rows);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete scan history record with Id {Id}", scanId);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task ClearHistoryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int rows = await _database.Connection.DeleteAllAsync<ScanHistoryEntity>().ConfigureAwait(false);
            _logger.LogInformation("Cleared all {Rows} records from scan history", rows);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear all scan history records");
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<int> GetCountAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
            return await _database.Connection.Table<ScanHistoryEntity>().CountAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get total count of scan history records");
            return 0;
        }
    }

    /// <summary>
    /// Maps a domain <see cref="ScanResult"/> model into a database <see cref="ScanHistoryEntity"/>.
    /// </summary>
    /// <param name="model">The scan result domain model.</param>
    /// <returns>The populated SQLite entity.</returns>
    public static ScanHistoryEntity ToEntity(ScanResult model)
    {
        return new ScanHistoryEntity
        {
            Id = model.Id,
            ProfileName = model.ProfileId?.ToString(),
            StartTime = model.StartTime,
            EndTime = model.EndTime ?? DateTime.UtcNow,
            TotalFilesScanned = model.TotalFilesScanned,
            TotalDuplicatesFound = model.TotalDuplicatesFound,
            TotalDuplicateSize = model.TotalDuplicateSize,
            TotalSpaceSaveable = model.TotalSpaceSaveable,
            Status = model.State.ToString()
        };
    }

    /// <summary>
    /// Maps a database <see cref="ScanHistoryEntity"/> to a domain <see cref="ScanResult"/> model.
    /// </summary>
    /// <param name="entity">The database entity.</param>
    /// <returns>The reconstituted domain model.</returns>
    public static ScanResult ToModel(ScanHistoryEntity entity)
    {
        var state = Enum.TryParse<ScanState>(entity.Status, ignoreCase: true, out var parsed)
            ? parsed
            : ScanState.Completed;

        Guid? profileId = Guid.TryParse(entity.ProfileName, out var pid) ? pid : null;

        return new ScanResult
        {
            Id = entity.Id,
            ProfileId = profileId,
            StartTime = entity.StartTime,
            EndTime = entity.EndTime,
            TotalFilesScanned = entity.TotalFilesScanned,
            TotalDuplicatesFound = entity.TotalDuplicatesFound,
            TotalDuplicateSize = entity.TotalDuplicateSize,
            TotalSpaceSaveable = entity.TotalSpaceSaveable,
            State = state
        };
    }
}
