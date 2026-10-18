using SQLite;

namespace DuplicateSlayer.Storage.Entities;

/// <summary>
/// SQLite entity storing historical scan execution summaries and metrics.
/// </summary>
[Table("ScanHistories")]
public class ScanHistoryEntity
{
    /// <summary>
    /// Gets or sets the unique scan run identifier.
    /// </summary>
    [PrimaryKey]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the name or identifier of the scan profile used, if any.
    /// </summary>
    [MaxLength(256)]
    public string? ProfileName { get; set; }

    /// <summary>
    /// Gets or sets the UTC start timestamp of the scan session.
    /// </summary>
    public DateTime StartTime { get; set; }

    /// <summary>
    /// Gets or sets the UTC end timestamp of the scan session.
    /// </summary>
    public DateTime EndTime { get; set; }

    /// <summary>
    /// Gets or sets the total number of files scanned during the session.
    /// </summary>
    public long TotalFilesScanned { get; set; }

    /// <summary>
    /// Gets or sets the total number of duplicate files detected.
    /// </summary>
    public long TotalDuplicatesFound { get; set; }

    /// <summary>
    /// Gets or sets the total size in bytes of all detected duplicate files.
    /// </summary>
    public long TotalDuplicateSize { get; set; }

    /// <summary>
    /// Gets or sets the estimated recoverable disk space in bytes.
    /// </summary>
    public long TotalSpaceSaveable { get; set; }

    /// <summary>
    /// Gets or sets the terminal execution state or status description (e.g. Completed, Cancelled, Error).
    /// </summary>
    [MaxLength(64)]
    public string Status { get; set; } = string.Empty;
}
