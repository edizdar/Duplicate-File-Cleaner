using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Represents an enumerated file with metadata, hash calculations, and duplicate resolution state.
/// </summary>
public partial class ScannedFile : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="Id"/>.
    /// </summary>
    [ObservableProperty]
    private Guid _id = Guid.NewGuid();

    /// <summary>
    /// Backing field for <see cref="FullPath"/>.
    /// </summary>
    [ObservableProperty]
    private string _fullPath = string.Empty;

    /// <summary>
    /// Backing field for <see cref="FileName"/>.
    /// </summary>
    [ObservableProperty]
    private string _fileName = string.Empty;

    /// <summary>
    /// Backing field for <see cref="Extension"/>.
    /// </summary>
    [ObservableProperty]
    private string _extension = string.Empty;

    /// <summary>
    /// Backing field for <see cref="DirectoryPath"/>.
    /// </summary>
    [ObservableProperty]
    private string _directoryPath = string.Empty;

    /// <summary>
    /// Backing field for <see cref="FileSize"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedFileSize))]
    private long _fileSize;

    /// <summary>
    /// Backing field for <see cref="CreatedDate"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime _createdDate;

    /// <summary>
    /// Backing field for <see cref="ModifiedDate"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime _modifiedDate;

    /// <summary>
    /// Backing field for <see cref="Hash"/>.
    /// </summary>
    [ObservableProperty]
    private string? _hash;

    /// <summary>
    /// Backing field for <see cref="PartialHash"/>.
    /// </summary>
    [ObservableProperty]
    private string? _partialHash;

    /// <summary>
    /// Backing field for <see cref="GroupId"/>.
    /// </summary>
    [ObservableProperty]
    private Guid? _groupId;

    /// <summary>
    /// Backing field for <see cref="IsSelected"/>.
    /// </summary>
    [ObservableProperty]
    private bool _isSelected;

    /// <summary>
    /// Backing field for <see cref="ThumbnailPath"/>.
    /// </summary>
    [ObservableProperty]
    private string? _thumbnailPath;

    /// <summary>
    /// Backing field for <see cref="MediaDuration"/>.
    /// </summary>
    [ObservableProperty]
    private TimeSpan? _mediaDuration;

    /// <summary>
    /// Backing field for <see cref="ImageWidth"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resolution))]
    private int? _imageWidth;

    /// <summary>
    /// Backing field for <see cref="ImageHeight"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Resolution))]
    private int? _imageHeight;

    /// <summary>
    /// Backing field for <see cref="AudioBitrate"/>.
    /// </summary>
    [ObservableProperty]
    private int? _audioBitrate;

    /// <summary>
    /// Backing field for <see cref="ExifData"/>.
    /// </summary>
    [ObservableProperty]
    private Dictionary<string, string>? _exifData;

    /// <summary>
    /// Gets a human-readable string representation of the file size.
    /// </summary>
    public string FormattedFileSize => ByteSizeFormatter.Format(FileSize);

    /// <summary>
    /// Gets a formatted string of the image or video resolution (e.g. "1920x1080"), or null if unavailable.
    /// </summary>
    public string? Resolution => (ImageWidth.HasValue && ImageHeight.HasValue)
        ? $"{ImageWidth.Value}x{ImageHeight.Value}"
        : null;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScannedFile"/> class.
    /// </summary>
    public ScannedFile()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ScannedFile"/> class with path and basic file attributes.
    /// </summary>
    /// <param name="fullPath">The complete file path.</param>
    /// <param name="fileSize">The file size in bytes.</param>
    /// <param name="createdDate">The file creation timestamp.</param>
    /// <param name="modifiedDate">The file last modified timestamp.</param>
    public ScannedFile(string fullPath, long fileSize, DateTime createdDate, DateTime modifiedDate)
    {
        Id = Guid.NewGuid();
        FullPath = fullPath;
        FileName = Path.GetFileName(fullPath);
        Extension = Path.GetExtension(fullPath);
        DirectoryPath = Path.GetDirectoryName(fullPath) ?? string.Empty;
        FileSize = fileSize;
        CreatedDate = createdDate;
        ModifiedDate = modifiedDate;
    }

    /// <summary>
    /// Invoked when <see cref="FullPath"/> is changed to update directory, filename, and extension if needed.
    /// </summary>
    /// <param name="value">The new file path value.</param>
    partial void OnFullPathChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            if (string.IsNullOrEmpty(FileName))
            {
                FileName = Path.GetFileName(value);
            }

            if (string.IsNullOrEmpty(Extension))
            {
                Extension = Path.GetExtension(value);
            }

            if (string.IsNullOrEmpty(DirectoryPath))
            {
                DirectoryPath = Path.GetDirectoryName(value) ?? string.Empty;
            }
        }
    }
}
