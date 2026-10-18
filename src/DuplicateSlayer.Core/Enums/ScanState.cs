namespace DuplicateSlayer.Core.Enums;

/// <summary>
/// Represents the execution state of an active or completed scan process.
/// </summary>
public enum ScanState
{
    /// <summary>
    /// The scanner is idle and awaiting instructions.
    /// </summary>
    Idle = 0,

    /// <summary>
    /// File discovery and directory traversal are actively underway.
    /// </summary>
    Scanning = 1,

    /// <summary>
    /// File hashes and checksums are being calculated for candidates.
    /// </summary>
    Hashing = 2,

    /// <summary>
    /// Detailed file comparisons and similarity evaluations are being performed.
    /// </summary>
    Comparing = 3,

    /// <summary>
    /// The scan process finished successfully.
    /// </summary>
    Completed = 4,

    /// <summary>
    /// The scan was explicitly cancelled by the user.
    /// </summary>
    Cancelled = 5,

    /// <summary>
    /// The scan encountered an unrecoverable error and terminated.
    /// </summary>
    Error = 6
}
