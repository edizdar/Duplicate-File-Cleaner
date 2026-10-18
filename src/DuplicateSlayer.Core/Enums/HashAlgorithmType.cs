namespace DuplicateSlayer.Core.Enums;

/// <summary>
/// Specifies the cryptographic or non-cryptographic hash algorithm used for file integrity and deduplication checks.
/// </summary>
public enum HashAlgorithmType
{
    /// <summary>
    /// xxHash3 algorithm; exceptionally fast non-cryptographic hashing ideal for high-throughput scans.
    /// </summary>
    XxHash3 = 0,

    /// <summary>
    /// BLAKE3 cryptographic hash function offering high speed, parallelism, and security.
    /// </summary>
    Blake3 = 1,

    /// <summary>
    /// Secure Hash Algorithm (256-bit); standard secure cryptographic digest.
    /// </summary>
    SHA256 = 2,

    /// <summary>
    /// Message Digest 5 algorithm; legacy 128-bit hash algorithm.
    /// </summary>
    MD5 = 3
}
