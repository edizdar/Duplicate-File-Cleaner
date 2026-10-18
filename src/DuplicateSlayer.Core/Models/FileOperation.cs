using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Records an executed file operation for audit tracking and reversible undo capabilities.
/// </summary>
public partial class FileOperation : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="Id"/>.
    /// </summary>
    [ObservableProperty]
    private Guid _id = Guid.NewGuid();

    /// <summary>
    /// Backing field for <see cref="Timestamp"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime _timestamp = DateTime.UtcNow;

    /// <summary>
    /// Backing field for <see cref="Action"/>.
    /// </summary>
    [ObservableProperty]
    private FileAction _action;

    /// <summary>
    /// Backing field for <see cref="SourcePath"/>.
    /// </summary>
    [ObservableProperty]
    private string _sourcePath = string.Empty;

    /// <summary>
    /// Backing field for <see cref="DestinationPath"/>.
    /// </summary>
    [ObservableProperty]
    private string? _destinationPath;

    /// <summary>
    /// Backing field for <see cref="FileSize"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedFileSize))]
    private long _fileSize;

    /// <summary>
    /// Backing field for <see cref="IsUndone"/>.
    /// </summary>
    [ObservableProperty]
    private bool _isUndone;

    /// <summary>
    /// Backing field for <see cref="UndoneTimestamp"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime? _undoneTimestamp;

    /// <summary>
    /// Gets a human-readable representation of the affected file size.
    /// </summary>
    public string FormattedFileSize => ByteSizeFormatter.Format(FileSize);

    /// <summary>
    /// Initializes a new instance of the <see cref="FileOperation"/> class.
    /// </summary>
    public FileOperation()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="FileOperation"/> class with action specifics.
    /// </summary>
    /// <param name="action">The file action executed.</param>
    /// <param name="sourcePath">The original file path.</param>
    /// <param name="fileSize">The file size in bytes.</param>
    /// <param name="destinationPath">The target destination path, if applicable.</param>
    public FileOperation(FileAction action, string sourcePath, long fileSize, string? destinationPath = null)
    {
        Id = Guid.NewGuid();
        Timestamp = DateTime.UtcNow;
        Action = action;
        SourcePath = sourcePath;
        FileSize = fileSize;
        DestinationPath = destinationPath;
        IsUndone = false;
    }

    /// <summary>
    /// Marks this operation as undone.
    /// </summary>
    public void MarkUndone()
    {
        IsUndone = true;
        UndoneTimestamp = DateTime.UtcNow;
    }
}
