using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Models;
using DuplicateSlayer.Storage.Entities;
using DuplicateSlayer.Storage.Interfaces;

namespace DuplicateSlayer.Storage;

/// <summary>
/// Repository managing CRUD and undo tracking operations for executed file actions.
/// </summary>
public class FileOperationRepository : IFileOperationRepository
{
    private readonly IAppDatabase _database;
    private readonly ILogger<FileOperationRepository> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileOperationRepository"/> class.
    /// </summary>
    /// <param name="database">The application database provider.</param>
    /// <param name="logger">Optional logger for file operation repository diagnostics.</param>
    public FileOperationRepository(IAppDatabase database, ILogger<FileOperationRepository>? logger = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? NullLogger<FileOperationRepository>.Instance;
    }

    /// <inheritdoc/>
    public async Task<FileOperationEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
            return await _database.Connection.FindAsync<FileOperationEntity>(id).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve file operation record with Id {Id}", id);
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task AddAsync(FileOperationEntity entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
            await _database.Connection.InsertAsync(entity).ConfigureAwait(false);
            _logger.LogDebug("Recorded file operation {Id} [{Action}] on {Path}", entity.Id, entity.Action, entity.SourcePath);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record file operation with Id {Id}", entity.Id);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task AddRangeAsync(IEnumerable<FileOperationEntity> entities, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entities);

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var list = entities.ToList();
            if (list.Count == 0)
            {
                return;
            }

            await _database.Connection.InsertAllAsync(list).ConfigureAwait(false);
            _logger.LogInformation("Recorded {Count} file operations in batch", list.Count);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to insert batch of file operations");
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task UpdateAsync(FileOperationEntity entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
            await _database.Connection.UpdateAsync(entity).ConfigureAwait(false);
            _logger.LogDebug("Updated file operation record {Id}", entity.Id);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update file operation record with Id {Id}", entity.Id);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
            int rows = await _database.Connection.DeleteAsync<FileOperationEntity>(id).ConfigureAwait(false);
            _logger.LogDebug("Deleted file operation record {Id} (rows affected: {Rows})", id, rows);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete file operation record with Id {Id}", id);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FileOperationEntity>> GetRecentOperationsAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int safeLimit = Math.Max(1, Math.Min(limit, 1000));

            var result = await _database.Connection.Table<FileOperationEntity>()
                .OrderByDescending(op => op.Timestamp)
                .Take(safeLimit)
                .ToListAsync()
                .ConfigureAwait(false);

            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve recent file operations (limit: {Limit})", limit);
            return Array.Empty<FileOperationEntity>();
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FileOperationEntity>> GetUndoableOperationsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var result = await _database.Connection.Table<FileOperationEntity>()
                .Where(op => !op.IsUndone)
                .OrderByDescending(op => op.Timestamp)
                .ToListAsync()
                .ConfigureAwait(false);

            return result;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve undoable file operations");
            return Array.Empty<FileOperationEntity>();
        }
    }

    /// <inheritdoc/>
    public async Task<bool> MarkAsUndoneAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var entity = await _database.Connection.FindAsync<FileOperationEntity>(id).ConfigureAwait(false);
            if (entity == null)
            {
                _logger.LogWarning("Operation with Id {Id} not found to mark undone", id);
                return false;
            }

            entity.IsUndone = true;
            entity.UndoneTimestamp = DateTime.UtcNow;

            await _database.Connection.UpdateAsync(entity).ConfigureAwait(false);
            _logger.LogInformation("Marked file operation {Id} as undone at {Time}", id, entity.UndoneTimestamp);
            return true;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to mark file operation {Id} as undone", id);
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);
            int rows = await _database.Connection.DeleteAllAsync<FileOperationEntity>().ConfigureAwait(false);
            _logger.LogInformation("Cleared all {Count} records from file operations log", rows);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear all file operation records");
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task SaveModelAsync(FileOperation operation, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        var entity = ToEntity(operation);
        await AddAsync(entity, cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<FileOperation>> GetRecentModelsAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        var entities = await GetRecentOperationsAsync(limit, cancellationToken).ConfigureAwait(false);
        return entities.Select(ToModel).ToList();
    }

    /// <summary>
    /// Converts a domain <see cref="FileOperation"/> model to a persistent <see cref="FileOperationEntity"/>.
    /// </summary>
    public static FileOperationEntity ToEntity(FileOperation model)
    {
        return new FileOperationEntity
        {
            Id = model.Id,
            Timestamp = model.Timestamp,
            Action = model.Action.ToString(),
            SourcePath = model.SourcePath,
            DestinationPath = model.DestinationPath,
            FileSize = model.FileSize,
            IsUndone = model.IsUndone,
            UndoneTimestamp = model.UndoneTimestamp
        };
    }

    /// <summary>
    /// Converts a persistent <see cref="FileOperationEntity"/> to a domain <see cref="FileOperation"/> model.
    /// </summary>
    public static FileOperation ToModel(FileOperationEntity entity)
    {
        var action = Enum.TryParse<FileAction>(entity.Action, ignoreCase: true, out var parsedAction)
            ? parsedAction
            : FileAction.Delete;

        var model = new FileOperation
        {
            Id = entity.Id,
            Timestamp = entity.Timestamp,
            Action = action,
            SourcePath = entity.SourcePath,
            DestinationPath = entity.DestinationPath,
            FileSize = entity.FileSize,
            IsUndone = entity.IsUndone,
            UndoneTimestamp = entity.UndoneTimestamp
        };

        return model;
    }
}
