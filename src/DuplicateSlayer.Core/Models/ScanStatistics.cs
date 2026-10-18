using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Aggregates quantitative performance and volume statistics from a scan session.
/// </summary>
public partial class ScanStatistics : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="TotalFiles"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilesPerSecond))]
    [NotifyPropertyChangedFor(nameof(FormattedFilesPerSecond))]
    [NotifyPropertyChangedFor(nameof(DuplicatePercentage))]
    [NotifyPropertyChangedFor(nameof(FormattedDuplicatePercentage))]
    private long _totalFiles;

    /// <summary>
    /// Backing field for <see cref="TotalSize"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedTotalSize))]
    private long _totalSize;

    /// <summary>
    /// Backing field for <see cref="DuplicateGroups"/>.
    /// </summary>
    [ObservableProperty]
    private int _duplicateGroups;

    /// <summary>
    /// Backing field for <see cref="DuplicateFiles"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DuplicatePercentage))]
    [NotifyPropertyChangedFor(nameof(FormattedDuplicatePercentage))]
    private int _duplicateFiles;

    /// <summary>
    /// Backing field for <see cref="DuplicateSize"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedDuplicateSize))]
    private long _duplicateSize;

    /// <summary>
    /// Backing field for <see cref="SpaceSaveable"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedSpaceSaveable))]
    private long _spaceSaveable;

    /// <summary>
    /// Backing field for <see cref="ScanDuration"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FilesPerSecond))]
    [NotifyPropertyChangedFor(nameof(FormattedFilesPerSecond))]
    [NotifyPropertyChangedFor(nameof(FormattedScanDuration))]
    private TimeSpan _scanDuration;

    /// <summary>
    /// Gets the scanning throughput rate in files processed per second.
    /// </summary>
    public double FilesPerSecond => ScanDuration.TotalSeconds > 0
        ? TotalFiles / ScanDuration.TotalSeconds
        : 0.0;

    /// <summary>
    /// Gets the percentage of total scanned files that are identified as duplicates.
    /// </summary>
    public double DuplicatePercentage => TotalFiles > 0
        ? ((double)DuplicateFiles / TotalFiles) * 100.0
        : 0.0;

    /// <summary>
    /// Gets a human-readable representation of total scanned size.
    /// </summary>
    public string FormattedTotalSize => ByteSizeFormatter.Format(TotalSize);

    /// <summary>
    /// Gets a human-readable representation of total duplicate size.
    /// </summary>
    public string FormattedDuplicateSize => ByteSizeFormatter.Format(DuplicateSize);

    /// <summary>
    /// Gets a human-readable representation of recoverable space.
    /// </summary>
    public string FormattedSpaceSaveable => ByteSizeFormatter.Format(SpaceSaveable);

    /// <summary>
    /// Gets a formatted string of the scan duration.
    /// </summary>
    public string FormattedScanDuration => $"{ScanDuration:hh\\:mm\\:ss\\.fff}";

    /// <summary>
    /// Gets a formatted string of file throughput speed.
    /// </summary>
    public string FormattedFilesPerSecond => $"{FilesPerSecond:N1} files/s";

    /// <summary>
    /// Gets a formatted string of the duplicate percentage.
    /// </summary>
    public string FormattedDuplicatePercentage => $"{DuplicatePercentage:F1}%";

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanStatistics"/> class.
    /// </summary>
    public ScanStatistics()
    {
    }

    /// <summary>
    /// Factory helper to generate statistics from a completed <see cref="ScanResult"/>.
    /// </summary>
    /// <param name="result">The scan result to summarize.</param>
    /// <returns>A populated <see cref="ScanStatistics"/> instance.</returns>
    public static ScanStatistics FromScanResult(ScanResult result)
    {
        int duplicateFiles = (int)result.TotalDuplicatesFound;
        int groupCount = result.Groups.Count;

        return new ScanStatistics
        {
            TotalFiles = result.TotalFilesScanned,
            TotalSize = result.Groups.Sum(static g => g.GroupSize),
            DuplicateGroups = groupCount,
            DuplicateFiles = duplicateFiles,
            DuplicateSize = result.TotalDuplicateSize,
            SpaceSaveable = result.TotalSpaceSaveable,
            ScanDuration = result.ElapsedTime
        };
    }
}
