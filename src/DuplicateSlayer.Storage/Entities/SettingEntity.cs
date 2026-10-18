using SQLite;

namespace DuplicateSlayer.Storage.Entities;

/// <summary>
/// SQLite entity storing key-value application settings with modification timestamp.
/// </summary>
[Table("Settings")]
public class SettingEntity
{
    /// <summary>
    /// Gets or sets the unique configuration setting key.
    /// </summary>
    [PrimaryKey]
    [MaxLength(256)]
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the serialized or raw string value of the setting.
    /// </summary>
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the UTC timestamp when the setting was last created or updated.
    /// </summary>
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
}
