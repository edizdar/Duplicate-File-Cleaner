namespace DuplicateSlayer.Core.Enums;

/// <summary>
/// Specifies the scanning mode and duplicate detection strategy.
/// </summary>
public enum ScanMode
{
    /// <summary>
    /// Quick scan comparing file sizes and partial hashes for fast detection.
    /// </summary>
    Quick = 0,

    /// <summary>
    /// Deep scan performing full cryptographic or non-cryptographic hash checks across entire files.
    /// </summary>
    Deep = 1,

    /// <summary>
    /// Image-specialized scan evaluating perceptual hashes, visual similarity, and resolution.
    /// </summary>
    ImageOnly = 2,

    /// <summary>
    /// Audio-specialized scan analyzing acoustic fingerprints, bitrates, and audio tags.
    /// </summary>
    AudioOnly = 3,

    /// <summary>
    /// Video-specialized scan comparing keyframe hashes, durations, and streams.
    /// </summary>
    VideoOnly = 4,

    /// <summary>
    /// Document-specialized scan comparing extracted textual and structural content.
    /// </summary>
    DocumentOnly = 5,

    /// <summary>
    /// Custom scan utilizing user-configured rules, filters, and comparison methods.
    /// </summary>
    Custom = 6
}
