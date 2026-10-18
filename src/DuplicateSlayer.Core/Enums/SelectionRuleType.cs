namespace DuplicateSlayer.Core.Enums;

/// <summary>
/// Specifies the duplicate selection rule strategy to determine which file in a duplicate group should be retained.
/// </summary>
public enum SelectionRuleType
{
    /// <summary>
    /// Retain the file with the most recent modification date and mark older files for action.
    /// </summary>
    KeepNewest = 0,

    /// <summary>
    /// Retain the file with the oldest creation or modification date and mark newer files for action.
    /// </summary>
    KeepOldest = 1,

    /// <summary>
    /// Retain the file with the largest file size (useful for lossy vs lossless media).
    /// </summary>
    KeepLargest = 2,

    /// <summary>
    /// Retain the file with the smallest file size.
    /// </summary>
    KeepSmallest = 3,

    /// <summary>
    /// Retain the image or video with the highest visual resolution (width x height).
    /// </summary>
    KeepHighestResolution = 4,

    /// <summary>
    /// Retain the audio or video file with the highest bitrate or audio fidelity.
    /// </summary>
    KeepHighestBitrate = 5,

    /// <summary>
    /// Retain the file matching a preferred path pattern or priority directory.
    /// </summary>
    KeepByPath = 6,

    /// <summary>
    /// Retain the file matching a preferred filename pattern (e.g. without copies, prefixes or suffixes).
    /// </summary>
    KeepByName = 7,

    /// <summary>
    /// Custom evaluation rule defined by advanced predicate or script.
    /// </summary>
    Custom = 8
}
