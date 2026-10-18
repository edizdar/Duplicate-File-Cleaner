using SQLite;

namespace DuplicateSlayer.Storage.Entities;

/// <summary>
/// SQLite entity representing a cached file hash record for fast repeat scans.
/// </summary>
[Table("CachedFileHashes")]
public class CachedFileHash
{
    /// <summary>
    /// Gets or sets the unique primary key identifier.
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the absolute path of the hashed file.
    /// Indexed for fast path lookups.
    /// </summary>
    [Indexed]
    [MaxLength(2048)]
    public string FilePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the file size in bytes at the time of caching.
    /// </summary>
    public long FileSize { get; set; }

    /// <summary>
    /// Gets or sets the file's last write/modification timestamp at the time of caching.
    /// </summary>
    public DateTime ModifiedDate { get; set; }

    /// <summary>
    /// Gets or sets the calculated cryptographic or non-cryptographic hash digest string.
    /// </summary>
    [MaxLength(128)]
    public string Hash { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the algorithm used to calculate the hash (e.g. SHA256, MD5, XxHash3).
    /// </summary>
    [MaxLength(32)]
    public string HashAlgorithm { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the UTC timestamp when this hash entry was cached.
    /// </summary>
    public DateTime CachedDate { get; set; } = DateTime.UtcNow;
}
