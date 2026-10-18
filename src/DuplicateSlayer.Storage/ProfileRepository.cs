using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using DuplicateSlayer.Core.Models;
using DuplicateSlayer.Storage.Entities;
using DuplicateSlayer.Storage.Interfaces;

namespace DuplicateSlayer.Storage;

/// <summary>
/// Repository managing storage, retrieval, and JSON serialization for <see cref="ScanProfile"/> configurations.
/// </summary>
public class ProfileRepository : IProfileRepository
{
    private readonly IAppDatabase _database;
    private readonly ILogger<ProfileRepository> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="ProfileRepository"/> class.
    /// </summary>
    /// <param name="database">The application database provider.</param>
    /// <param name="logger">Optional logger for profile repository diagnostics.</param>
    public ProfileRepository(IAppDatabase database, ILogger<ProfileRepository>? logger = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? NullLogger<ProfileRepository>.Instance;

        _jsonOptions = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() }
        };
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<ScanProfile>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var entities = await _database.Connection.Table<ScanProfileEntity>()
                .OrderBy(p => p.Name)
                .ToListAsync()
                .ConfigureAwait(false);

            var profiles = new List<ScanProfile>(entities.Count);
            foreach (var entity in entities)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    break;
                }

                var profile = DeserializeProfile(entity);
                if (profile != null)
                {
                    profiles.Add(profile);
                }
            }

            return profiles;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve all scan profiles");
            return Array.Empty<ScanProfile>();
        }
    }

    /// <inheritdoc/>
    public async Task<ScanProfile?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var entity = await _database.Connection.FindAsync<ScanProfileEntity>(id).ConfigureAwait(false);
            return entity != null ? DeserializeProfile(entity) : null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve scan profile by Id {Id}", id);
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task<ScanProfile?> GetByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var entity = await _database.Connection.Table<ScanProfileEntity>()
                .Where(p => p.Name == name)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);

            return entity != null ? DeserializeProfile(entity) : null;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve scan profile by Name '{Name}'", name);
            return null;
        }
    }

    /// <inheritdoc/>
    public async Task SaveAsync(ScanProfile profile, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profile);

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            string jsonData = JsonSerializer.Serialize(profile, _jsonOptions);

            var existing = await _database.Connection.FindAsync<ScanProfileEntity>(profile.Id).ConfigureAwait(false);
            if (existing != null)
            {
                existing.Name = profile.Name;
                existing.JsonData = jsonData;
                existing.ModifiedDate = DateTime.UtcNow;

                await _database.Connection.UpdateAsync(existing).ConfigureAwait(false);
                _logger.LogInformation("Updated scan profile '{Name}' ({Id})", profile.Name, profile.Id);
            }
            else
            {
                var newEntity = new ScanProfileEntity
                {
                    Id = profile.Id,
                    Name = profile.Name,
                    JsonData = jsonData,
                    CreatedDate = profile.CreatedDate,
                    ModifiedDate = DateTime.UtcNow
                };

                await _database.Connection.InsertAsync(newEntity).ConfigureAwait(false);
                _logger.LogInformation("Saved new scan profile '{Name}' ({Id})", profile.Name, profile.Id);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save scan profile '{Name}' ({Id})", profile.Name, profile.Id);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int rows = await _database.Connection.DeleteAsync<ScanProfileEntity>(id).ConfigureAwait(false);
            _logger.LogInformation("Deleted scan profile {Id} (rows affected: {Rows})", id, rows);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete scan profile {Id}", id);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> ExistsAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int count = await _database.Connection.Table<ScanProfileEntity>()
                .Where(p => p.Name == name)
                .CountAsync()
                .ConfigureAwait(false);

            return count > 0;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to verify existence of scan profile '{Name}'", name);
            return false;
        }
    }

    private ScanProfile? DeserializeProfile(ScanProfileEntity entity)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(entity.JsonData))
            {
                return new ScanProfile(entity.Name) { Id = entity.Id };
            }

            var profile = JsonSerializer.Deserialize<ScanProfile>(entity.JsonData, _jsonOptions);
            if (profile != null)
            {
                // Ensure synchronization between entity metadata and model
                profile.Id = entity.Id;
                if (string.IsNullOrWhiteSpace(profile.Name))
                {
                    profile.Name = entity.Name;
                }
            }

            return profile;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to deserialize scan profile data for entity {Id} ('{Name}')", entity.Id, entity.Name);
            // Fallback to minimal profile rather than crashing
            return new ScanProfile(entity.Name) { Id = entity.Id };
        }
    }
}
