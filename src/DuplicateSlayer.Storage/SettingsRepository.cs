using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using DuplicateSlayer.Storage.Entities;
using DuplicateSlayer.Storage.Interfaces;

namespace DuplicateSlayer.Storage;

/// <summary>
/// Repository managing key-value application settings using SQLite.
/// Supports primitives, strings, date/time values, and complex objects via JSON serialization.
/// </summary>
public class SettingsRepository : ISettingsRepository
{
    private readonly IAppDatabase _database;
    private readonly ILogger<SettingsRepository> _logger;
    private readonly JsonSerializerOptions _jsonOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="SettingsRepository"/> class.
    /// </summary>
    /// <param name="database">The application database provider.</param>
    /// <param name="logger">Optional logger for settings operations diagnostics.</param>
    public SettingsRepository(IAppDatabase database, ILogger<SettingsRepository>? logger = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger ?? NullLogger<SettingsRepository>.Instance;

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() }
        };
    }

    /// <inheritdoc/>
    public async Task<T?> GetAsync<T>(string key, T? defaultValue = default, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return defaultValue;
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var entity = await _database.Connection.FindAsync<SettingEntity>(key).ConfigureAwait(false);
            if (entity == null || entity.Value == null)
            {
                return defaultValue;
            }

            return ConvertFromString<T>(entity.Value, defaultValue);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to retrieve setting for key '{Key}'. Returning default value.", key);
            return defaultValue;
        }
    }

    /// <inheritdoc/>
    public async Task SetAsync<T>(string key, T value, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("Setting key cannot be null or empty.", nameof(key));
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            string stringValue = ConvertToString(value);

            var existing = await _database.Connection.FindAsync<SettingEntity>(key).ConfigureAwait(false);
            if (existing != null)
            {
                existing.Value = stringValue;
                existing.UpdatedDate = DateTime.UtcNow;

                await _database.Connection.UpdateAsync(existing).ConfigureAwait(false);
                _logger.LogTrace("Updated setting key '{Key}'", key);
            }
            else
            {
                var newEntity = new SettingEntity
                {
                    Key = key,
                    Value = stringValue,
                    UpdatedDate = DateTime.UtcNow
                };

                await _database.Connection.InsertAsync(newEntity).ConfigureAwait(false);
                _logger.LogTrace("Inserted setting key '{Key}'", key);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist setting for key '{Key}'", key);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> HasKeyAsync(string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int count = await _database.Connection.Table<SettingEntity>()
                .Where(s => s.Key == key)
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
            _logger.LogError(ex, "Failed to check existence for key '{Key}'", key);
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int rows = await _database.Connection.DeleteAsync<SettingEntity>(key).ConfigureAwait(false);
            _logger.LogDebug("Deleted setting key '{Key}' (rows affected: {Rows})", key, rows);
            return rows > 0;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete setting for key '{Key}'", key);
            return false;
        }
    }

    /// <inheritdoc/>
    public async Task ClearAllAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            int rows = await _database.Connection.DeleteAllAsync<SettingEntity>().ConfigureAwait(false);
            _logger.LogInformation("Cleared all {Count} settings from storage", rows);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clear all application settings");
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<string, string>> GetAllRawAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _database.InitializeAsync(cancellationToken).ConfigureAwait(false);

            var list = await _database.Connection.Table<SettingEntity>().ToListAsync().ConfigureAwait(false);
            return list.ToDictionary(s => s.Key, s => s.Value, StringComparer.Ordinal);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve all raw settings");
            return new Dictionary<string, string>();
        }
    }

    private T? ConvertFromString<T>(string rawValue, T? defaultValue)
    {
        var targetType = typeof(T);

        // Direct string match
        if (targetType == typeof(string))
        {
            return (T)(object)rawValue;
        }

        // Nullable unwrap
        var underlyingType = Nullable.GetUnderlyingType(targetType) ?? targetType;

        try
        {
            if (underlyingType == typeof(bool))
            {
                return (T)(object)bool.Parse(rawValue);
            }

            if (underlyingType == typeof(int))
            {
                return (T)(object)int.Parse(rawValue, CultureInfo.InvariantCulture);
            }

            if (underlyingType == typeof(long))
            {
                return (T)(object)long.Parse(rawValue, CultureInfo.InvariantCulture);
            }

            if (underlyingType == typeof(double))
            {
                return (T)(object)double.Parse(rawValue, CultureInfo.InvariantCulture);
            }

            if (underlyingType == typeof(float))
            {
                return (T)(object)float.Parse(rawValue, CultureInfo.InvariantCulture);
            }

            if (underlyingType == typeof(decimal))
            {
                return (T)(object)decimal.Parse(rawValue, CultureInfo.InvariantCulture);
            }

            if (underlyingType == typeof(DateTime))
            {
                return (T)(object)DateTime.Parse(rawValue, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            }

            if (underlyingType == typeof(TimeSpan))
            {
                return (T)(object)TimeSpan.Parse(rawValue, CultureInfo.InvariantCulture);
            }

            if (underlyingType == typeof(Guid))
            {
                return (T)(object)Guid.Parse(rawValue);
            }

            if (underlyingType.IsEnum)
            {
                return (T)Enum.Parse(underlyingType, rawValue, ignoreCase: true);
            }

            // Complex object fallback via JSON
            var result = JsonSerializer.Deserialize<T>(rawValue, _jsonOptions);
            return result ?? defaultValue;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to convert raw setting value '{RawValue}' to type {Type}. Returning default.", rawValue, targetType.Name);
            return defaultValue;
        }
    }

    private string ConvertToString<T>(T value)
    {
        if (value is null)
        {
            return string.Empty;
        }

        if (value is string s)
        {
            return s;
        }

        var type = typeof(T);
        var underlyingType = Nullable.GetUnderlyingType(type) ?? type;

        if (underlyingType == typeof(bool) ||
            underlyingType == typeof(int) ||
            underlyingType == typeof(long) ||
            underlyingType == typeof(double) ||
            underlyingType == typeof(float) ||
            underlyingType == typeof(decimal) ||
            underlyingType == typeof(Guid) ||
            underlyingType.IsEnum)
        {
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        if (value is DateTime dt)
        {
            return dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        }

        if (value is TimeSpan ts)
        {
            return ts.ToString("c", CultureInfo.InvariantCulture);
        }

        // Serialize complex objects as JSON
        return JsonSerializer.Serialize(value, _jsonOptions);
    }
}
