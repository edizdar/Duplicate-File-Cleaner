using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Encapsulates the complete outcome and metrics of an executed duplicate scan session.
/// </summary>
public partial class ScanResult : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="Id"/>.
    /// </summary>
    [ObservableProperty]
    private Guid _id = Guid.NewGuid();

    /// <summary>
    /// Backing field for <see cref="ProfileId"/>.
    /// </summary>
    [ObservableProperty]
    private Guid? _profileId;

    /// <summary>
    /// Backing field for <see cref="StartTime"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ElapsedTime))]
    [NotifyPropertyChangedFor(nameof(FormattedElapsedTime))]
    private DateTime _startTime = DateTime.UtcNow;

    /// <summary>
    /// Backing field for <see cref="EndTime"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ElapsedTime))]
    [NotifyPropertyChangedFor(nameof(FormattedElapsedTime))]
    private DateTime? _endTime;

    /// <summary>
    /// Backing field for <see cref="TotalFilesScanned"/>.
    /// </summary>
    [ObservableProperty]
    private long _totalFilesScanned;

    /// <summary>
    /// Backing field for <see cref="TotalDuplicatesFound"/>.
    /// </summary>
    [ObservableProperty]
    private long _totalDuplicatesFound;

    /// <summary>
    /// Backing field for <see cref="TotalDuplicateSize"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedTotalDuplicateSize))]
    private long _totalDuplicateSize;

    /// <summary>
    /// Backing field for <see cref="TotalSpaceSaveable"/>.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormattedTotalSpaceSaveable))]
    private long _totalSpaceSaveable;

    /// <summary>
    /// Backing field for <see cref="Groups"/>.
    /// </summary>
    [ObservableProperty]
    private ObservableCollection<DuplicateGroup> _groups = [];

    /// <summary>
    /// Backing field for <see cref="State"/>.
    /// </summary>
    [ObservableProperty]
    private ScanState _state = ScanState.Idle;

    /// <summary>
    /// Backing field for <see cref="ErrorMessage"/>.
    /// </summary>
    [ObservableProperty]
    private string? _errorMessage;

    /// <summary>
    /// Gets the duration of the scan process.
    /// </summary>
    public TimeSpan ElapsedTime => (EndTime ?? DateTime.UtcNow) - StartTime;

    /// <summary>
    /// Gets a formatted string representing the elapsed scan duration.
    /// </summary>
    public string FormattedElapsedTime => $"{ElapsedTime:hh\\:mm\\:ss\\.fff}";

    /// <summary>
    /// Gets a human-readable representation of total duplicate size.
    /// </summary>
    public string FormattedTotalDuplicateSize => ByteSizeFormatter.Format(TotalDuplicateSize);

    /// <summary>
    /// Gets a human-readable representation of total recoverable space.
    /// </summary>
    public string FormattedTotalSpaceSaveable => ByteSizeFormatter.Format(TotalSpaceSaveable);

    /// <summary>
    /// Initializes a new instance of the <see cref="ScanResult"/> class.
    /// </summary>
    public ScanResult()
    {
    }

    /// <summary>
    /// Recalculates summary metrics (<see cref="TotalDuplicatesFound"/>, <see cref="TotalDuplicateSize"/>, <see cref="TotalSpaceSaveable"/>)
    /// based on the contents of <see cref="Groups"/>.
    /// </summary>
    public void RecalculateTotals()
    {
        TotalDuplicatesFound = Groups.Sum(static g => Math.Max(0, g.FileCount - 1));
        TotalDuplicateSize = Groups.Sum(static g => g.GroupSize);
        TotalSpaceSaveable = Groups.Sum(static g => g.SpaceSaveable);
    }
}
