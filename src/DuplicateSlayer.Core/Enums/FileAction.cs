namespace DuplicateSlayer.Core.Enums;

/// <summary>
/// Specifies the operation to execute on duplicate files during resolution.
/// </summary>
public enum FileAction
{
    /// <summary>
    /// Permanently deletes the file from disk.
    /// </summary>
    Delete = 0,

    /// <summary>
    /// Safely moves the file to the system Recycle Bin or Trash.
    /// </summary>
    RecycleBin = 1,

    /// <summary>
    /// Relocates the file to a designated archive or quarantine directory.
    /// </summary>
    MoveToFolder = 2,

    /// <summary>
    /// Replaces the duplicate file with an NTFS hard link pointing to the original preserved file.
    /// </summary>
    HardLink = 3,

    /// <summary>
    /// Replaces the duplicate file with a symbolic link pointing to the original preserved file.
    /// </summary>
    SymbolicLink = 4,

    /// <summary>
    /// Renames the duplicate file according to a defined pattern.
    /// </summary>
    Rename = 5
}
