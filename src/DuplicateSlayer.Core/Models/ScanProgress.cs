using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Immutable record reporting ongoing progress details during file scanning, hashing, or comparison.
/// </summary>
/// <param name="CurrentFile">The full path or filename currently being processed.</param>
/// <param name="ProcessedFiles">The count of files processed so far.</param>
/// <param name="TotalFiles">The estimated or total count of files discovered.</param>
/// <param name="CurrentPhase">A human-readable label indicating the current scan phase (e.g. "Scanning", "Hashing").</param>
/// <param name="PercentComplete">Overall progress percentage (0.0 to 100.0).</param>
/// <param name="BytesProcessed">Total number of bytes read or hashed so far.</param>
/// <param name="TotalBytes">Total estimated bytes to process.</param>
/// <param name="EstimatedTimeRemaining">Estimated time remaining until completion, if available.</param>
public sealed record ScanProgress(
    string CurrentFile = "",
    long ProcessedFiles = 0,
    long TotalFiles = 0,
    string CurrentPhase = "",
    double PercentComplete = 0.0,
    long BytesProcessed = 0,
    long TotalBytes = 0,
    TimeSpan? EstimatedTimeRemaining = null)
{
    /// <summary>
    /// Gets a human-readable representation of bytes processed.
    /// </summary>
    public string FormattedBytesProcessed => ByteSizeFormatter.Format(BytesProcessed);

    /// <summary>
    /// Gets a human-readable representation of total bytes.
    /// </summary>
    public string FormattedTotalBytes => ByteSizeFormatter.Format(TotalBytes);

    /// <summary>
    /// Gets a formatted string of the estimated time remaining (e.g. "01:23" or "--").
    /// </summary>
    public string FormattedEstimatedTimeRemaining => EstimatedTimeRemaining.HasValue
        ? $"{EstimatedTimeRemaining.Value:hh\\:mm\\:ss}"
        : "--:--:--";
}
