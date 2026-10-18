using SQLite;

namespace DuplicateSlayer.Storage.Entities;

/// <summary>
/// SQLite entity storing audit records of executed file operations (deletions, moves, hardlinks) with undo metadata.
/// </summary>
[Table("FileOperations")]
public class FileOperationEntity
{
    /// <summary>
    /// Gets or sets the unique identifier of the file operation.
    /// </summary>
    [PrimaryKey]
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Gets or sets the UTC timestamp when the operation was performed.
    /// </summary>
    [Indexed]
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets or sets the action type string (e.g. Delete, RecycleBin, MoveToFolder, HardLink, SymbolicLink).
    /// </summary>
    [MaxLength(64)]
    public string Action { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the primary source file path affected by the operation.
    /// </summary>
    [MaxLength(2048)]
    public string SourcePath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the destination file or directory path, if applicable (e.g. for moves or links).
    /// </summary>
    [MaxLength(2048)]
    public string? DestinationPath { get; set; }

    /// <summary>
    /// Gets or sets the file size in bytes at the time of operation.
    /// </summary>
    public long FileSize { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether this operation has been undone / reverted.
    /// </summary>
    [Indexed]
    public bool IsUndone { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when the operation was reverted, if applicable.
    /// </summary>
    public DateTime? UndoneTimestamp { get; set; }
}
