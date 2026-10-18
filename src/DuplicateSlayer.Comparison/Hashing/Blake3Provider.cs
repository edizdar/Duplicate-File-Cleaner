using System.Buffers;
using System.Security.Cryptography;

namespace DuplicateSlayer.Comparison.Hashing;

/// <summary>
/// Provides hash calculation routines intended for the BLAKE3 algorithm.
/// <para>
/// NOTE: Until native BLAKE3 bindings (such as Blake3.NET) are packaged, this provider uses
/// a managed SHA256 fallback from <see cref="System.Security.Cryptography"/> to preserve API compatibility.
/// When Blake3.NET is linked, replace this fallback with Blake3.Hasher.
/// </para>
/// </summary>
public static class Blake3Provider
{
    private const int DefaultBufferSize = 81920; // 80 KB buffer for optimal sequential read throughput

    /// <summary>
    /// Computes the complete hash for the specified file asynchronously using the BLAKE3 fallback (SHA256).
    /// </summary>
    /// <param name="filePath">The absolute path to the file on disk.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A hexadecimal string representing the computed hash.</returns>
    public static async Task<string> ComputeHashAsync(string filePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var fileStreamOptions = new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            BufferSize = DefaultBufferSize
        };

        await using var stream = new FileStream(filePath, fileStreamOptions);
        return await ComputeHashAsync(stream, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Computes the hash of the provided stream asynchronously using the BLAKE3 fallback (SHA256).
    /// </summary>
    /// <param name="stream">The readable stream containing binary content.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A hexadecimal string representing the computed hash.</returns>
    public static async Task<string> ComputeHashAsync(Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(DefaultBufferSize);

        try
        {
            int bytesRead;
            while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, DefaultBufferSize), ct).ConfigureAwait(false)) > 0)
            {
                sha256.AppendData(buffer.AsSpan(0, bytesRead));
            }

            byte[] hashBytes = sha256.GetHashAndReset();
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Computes a fast partial hash by hashing only the first and last chunk of the file using the BLAKE3 fallback (SHA256).
    /// If the file size is less than or equal to two chunks, the entire file is hashed.
    /// </summary>
    /// <param name="filePath">The absolute path to the file.</param>
    /// <param name="chunkSize">The chunk size in bytes to read from start and end (defaults to 4096 bytes).</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A hexadecimal string representing the partial hash.</returns>
    public static async Task<string> ComputePartialHashAsync(string filePath, int chunkSize = 4096, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var fileStreamOptions = new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.Asynchronous,
            BufferSize = chunkSize
        };

        await using var stream = new FileStream(filePath, fileStreamOptions);
        long length = stream.Length;

        if (length <= chunkSize * 2L)
        {
            return await ComputeHashAsync(stream, ct).ConfigureAwait(false);
        }

        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);

        try
        {
            // Read first chunk
            int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, chunkSize), ct).ConfigureAwait(false);
            if (bytesRead > 0)
            {
                sha256.AppendData(buffer.AsSpan(0, bytesRead));
            }

            // Seek to end minus chunkSize
            stream.Seek(-chunkSize, SeekOrigin.End);

            // Read last chunk
            bytesRead = await stream.ReadAsync(buffer.AsMemory(0, chunkSize), ct).ConfigureAwait(false);
            if (bytesRead > 0)
            {
                sha256.AppendData(buffer.AsSpan(0, bytesRead));
            }

            byte[] hashBytes = sha256.GetHashAndReset();
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
