namespace DuplicateSlayer.Core.Enums;

/// <summary>
/// Defines the method used to detect and evaluate similarity between candidate duplicate files.
/// </summary>
public enum ComparisonMethod
{
    /// <summary>
    /// Exact binary content or hash comparison.
    /// </summary>
    Content = 0,

    /// <summary>
    /// Filename-based comparison (with or without extension).
    /// </summary>
    Name = 1,

    /// <summary>
    /// Exact file size matching in bytes.
    /// </summary>
    Size = 2,

    /// <summary>
    /// Timestamp matching based on creation or modification dates.
    /// </summary>
    Date = 3,

    /// <summary>
    /// Perceptual visual hash comparison for images (e.g., pHash, dHash, aHash).
    /// </summary>
    ImagePerceptual = 4,

    /// <summary>
    /// Direct pixel-difference or color histogram comparison for images.
    /// </summary>
    ImageDifference = 5,

    /// <summary>
    /// Structural Similarity Index Measure (SSIM) for visual image comparison.
    /// </summary>
    ImageSSIM = 6,

    /// <summary>
    /// Acoustic audio fingerprinting (e.g., Chromaprint / AcoustID).
    /// </summary>
    AudioFingerprint = 7,

    /// <summary>
    /// Audio metadata tag comparison (e.g., Artist, Album, Title).
    /// </summary>
    AudioTag = 8,

    /// <summary>
    /// Video keyframe visual hashing and frame sequence comparison.
    /// </summary>
    VideoFrame = 9,

    /// <summary>
    /// Plain-text extraction and structural text similarity for documents.
    /// </summary>
    DocumentText = 10
}
