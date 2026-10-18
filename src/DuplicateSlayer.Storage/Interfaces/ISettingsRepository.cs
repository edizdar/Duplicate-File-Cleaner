namespace DuplicateSlayer.Storage.Interfaces;

/// <summary>
/// Repository contract for persistent, strongly-typed application setting storage.
/// </summary>
public interface ISettingsRepository
{
    /// <summary>
    /// Retrieves a setting by key, deserializing or casting to the requested type <typeparamref name="T"/>.
    /// Returns the provided default value if the key does not exist or deserialization fails.
    /// </summary>
    /// <typeparam name="T">The target type to deserialize the setting value into.</typeparam>
    /// <param name="key">The configuration key name.</param>
    /// <param name="defaultValue">The fallback default value to return if not found.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>The stored value converted to <typeparamref name="T"/>, or <paramref name="defaultValue"/>.</returns>
    Task<T?> GetAsync<T>(string key, T? defaultValue = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists or updates a strongly-typed setting value under the specified key.
    /// Values are stored as strings (native conversions for primitives, JSON for complex objects).
    /// </summary>
    /// <typeparam name="T">The type of the setting value.</typeparam>
    /// <param name="key">The configuration key name.</param>
    /// <param name="value">The value to store.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the save operation.</returns>
    Task SetAsync<T>(string key, T value, CancellationToken cancellationToken = default);

    /// <summary>
    /// Determines whether a setting entry exists for the given key.
    /// </summary>
    /// <param name="key">The configuration key name.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>True if the key exists in the settings store; otherwise, false.</returns>
    Task<bool> HasKeyAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes a specific setting entry from storage.
    /// </summary>
    /// <param name="key">The configuration key name to delete.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>True if the setting was found and deleted; otherwise, false.</returns>
    Task<bool> DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes all stored settings from the database.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the clear operation.</returns>
    Task ClearAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves all raw key-value pairs stored in the settings table.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A read-only dictionary containing all raw string key-value settings.</returns>
    Task<IReadOnlyDictionary<string, string>> GetAllRawAsync(CancellationToken cancellationToken = default);
}
