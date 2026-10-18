using SQLite;

namespace DuplicateSlayer.Storage.Entities;

/// <summary>
/// SQLite entity storing user-defined scan profile configurations in serialized JSON format.
/// </summary>
[Table("ScanProfiles")]
public class ScanProfileEntity
{
    /// <summary>
    /// Gets or sets the unique scan profile identifier.
    /// </summary>
    [PrimaryKey]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the friendly profile name.
    /// </summary>
    [Indexed]
    [MaxLength(256)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the full scan profile configuration serialized as JSON text.
    /// </summary>
    public string JsonData { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the UTC creation timestamp.
    /// </summary>
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the UTC last modification timestamp.
    /// </summary>
    public DateTime ModifiedDate { get; set; } = DateTime.UtcNow;
}
