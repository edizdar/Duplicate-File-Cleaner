using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Enums;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Configurable profile containing search criteria, filters, and algorithm parameters for a scan session.
/// </summary>
public partial class ScanProfile : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="Id"/>.
    /// </summary>
    [ObservableProperty]
    private Guid _id = Guid.NewGuid();

    /// <summary>
    /// Backing field for <see cref="Name"/>.
    /// </summary>
    [ObservableProperty]
    private string _name = "Default Profile";

    /// <summary>
    /// Backing field for <see cref="SearchPaths"/>.
    /// </summary>
    [ObservableProperty]
    private List<string> _searchPaths = [];

    /// <summary>
    /// Backing field for <see cref="ExcludePaths"/>.
    /// </summary>
    [ObservableProperty]
    private List<string> _excludePaths = [];

    /// <summary>
    /// Backing field for <see cref="ScanMode"/>.
    /// </summary>
    [ObservableProperty]
    private ScanMode _scanMode = ScanMode.Quick;

    /// <summary>
    /// Backing field for <see cref="HashAlgorithm"/>.
    /// </summary>
    [ObservableProperty]
    private HashAlgorithmType _hashAlgorithm = HashAlgorithmType.XxHash3;

    /// <summary>
    /// Backing field for <see cref="IncludeExtensions"/>.
    /// </summary>
    [ObservableProperty]
    private List<string> _includeExtensions = [];

    /// <summary>
    /// Backing field for <see cref="ExcludeExtensions"/>.
    /// </summary>
    [ObservableProperty]
    private List<string> _excludeExtensions = [];

    /// <summary>
    /// Backing field for <see cref="MinFileSize"/>.
    /// </summary>
    [ObservableProperty]
    private long? _minFileSize;

    /// <summary>
    /// Backing field for <see cref="MaxFileSize"/>.
    /// </summary>
    [ObservableProperty]
    private long? _maxFileSize;

    /// <summary>
    /// Backing field for <see cref="MinDate"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime? _minDate;

    /// <summary>
    /// Backing field for <see cref="MaxDate"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime? _maxDate;

    /// <summary>
    /// Backing field for <see cref="IncludeSubfolders"/>.
    /// </summary>
    [ObservableProperty]
    private bool _includeSubfolders = true;

    /// <summary>
    /// Backing field for <see cref="IncludeHiddenFiles"/>.
    /// </summary>
    [ObservableProperty]
    private bool _includeHiddenFiles;

    /// <summary>
    /// Backing field for <see cref="IncludeSystemFiles"/>.
    /// </summary>
    [ObservableProperty]
    private bool _includeSystemFiles;

    /// <summary>
    /// Backing field for <see cref="IncludeArchives"/>.
    /// </summary>
    [ObservableProperty]
    private bool _includeArchives;

    /// <summary>
    /// Backing field for <see cref="ImageSimilarityThreshold"/>.
    /// </summary>
    [ObservableProperty]
    private double _imageSimilarityThreshold = 90.0;

    /// <summary>
    /// Backing field for <see cref="AudioSimilarityThreshold"/>.
    /// </summary>
    [ObservableProperty]
    private double _audioSimilarityThreshold = 85.0;

    /// <summary>
    /// Backing field for <see cref="CreatedDate"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime _createdDate = DateTime.UtcNow;

    /// <summary>
    /// Backing field for <see cref="LastUsedDate"/>.
    /// </summary>
    [ObservableProperty]
    private DateTime? _lastUsedDate;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanProfile"/> class.
    /// </summary>
    public ScanProfile()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanProfile"/> class with a custom name.
    /// </summary>
    /// <param name="name">The friendly name of the scan profile.</param>
    public ScanProfile(string name)
    {
        _name = name;
    }

    /// <summary>
    /// Creates a deep clone of the current scan profile.
    /// </summary>
    /// <returns>A new <see cref="ScanProfile"/> with cloned settings.</returns>
    public ScanProfile Clone()
    {
        return new ScanProfile
        {
            Id = Guid.NewGuid(),
            Name = $"{Name} (Copy)",
            SearchPaths = [.. SearchPaths],
            ExcludePaths = [.. ExcludePaths],
            ScanMode = ScanMode,
            HashAlgorithm = HashAlgorithm,
            IncludeExtensions = [.. IncludeExtensions],
            ExcludeExtensions = [.. ExcludeExtensions],
            MinFileSize = MinFileSize,
            MaxFileSize = MaxFileSize,
            MinDate = MinDate,
            MaxDate = MaxDate,
            IncludeSubfolders = IncludeSubfolders,
            IncludeHiddenFiles = IncludeHiddenFiles,
            IncludeSystemFiles = IncludeSystemFiles,
            IncludeArchives = IncludeArchives,
            ImageSimilarityThreshold = ImageSimilarityThreshold,
            AudioSimilarityThreshold = AudioSimilarityThreshold,
            CreatedDate = DateTime.UtcNow,
            LastUsedDate = LastUsedDate
        };
    }

    /// <summary>
    /// Factory method providing a preconfigured default scan profile.
    /// </summary>
    /// <returns>A default <see cref="ScanProfile"/> instance.</returns>
    public static ScanProfile CreateDefault() => new()
    {
        Name = "Default Scan",
        ScanMode = ScanMode.Quick,
        HashAlgorithm = HashAlgorithmType.XxHash3,
        IncludeSubfolders = true,
        IncludeHiddenFiles = false,
        IncludeSystemFiles = false,
        IncludeArchives = false,
        ImageSimilarityThreshold = 90.0,
        AudioSimilarityThreshold = 85.0
    };
}
