using System.Buffers;
using System.IO.Hashing;

namespace DuplicateSlayer.Comparison.Hashing;

/// <summary>
/// Provides high-performance non-cryptographic hash calculations based on xxHash3 (64-bit).
/// </summary>
public static class XxHashProvider
{
    private const int DefaultBufferSize = 81920; // 80 KB buffer for optimal sequential read throughput

    /// <summary>
    /// Computes the complete 64-bit xxHash3 hash for the specified file asynchronously.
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
    /// Computes the 64-bit xxHash3 hash of the provided stream asynchronously.
    /// </summary>
    /// <param name="stream">The readable stream containing binary content.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A hexadecimal string representing the computed hash.</returns>
    public static async Task<string> ComputeHashAsync(Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        var hasher = new XxHash3();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(DefaultBufferSize);

        try
        {
            int bytesRead;
            while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, DefaultBufferSize), ct).ConfigureAwait(false)) > 0)
            {
                hasher.Append(buffer.AsSpan(0, bytesRead));
            }

            byte[] hashBytes = hasher.GetCurrentHash();
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Computes a fast partial xxHash3 hash by hashing only the first and last chunk of the file.
    /// If the file size is less than or equal to two chunks, the entire file is hashed.
    /// </summary>
    /// <param name="filePath">The absolute path to the file.</param>
    /// <param name="chunkSize">The chunk size in bytes to read from the start and end (defaults to 4096 bytes).</param>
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

        var hasher = new XxHash3();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(chunkSize);

        try
        {
            // Read first chunk
            int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, chunkSize), ct).ConfigureAwait(false);
            if (bytesRead > 0)
            {
                hasher.Append(buffer.AsSpan(0, bytesRead));
            }

            // Seek to end minus chunkSize
            stream.Seek(-chunkSize, SeekOrigin.End);

            // Read last chunk
            bytesRead = await stream.ReadAsync(buffer.AsMemory(0, chunkSize), ct).ConfigureAwait(false);
            if (bytesRead > 0)
            {
                hasher.Append(buffer.AsSpan(0, bytesRead));
            }

            byte[] hashBytes = hasher.GetCurrentHash();
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }
}
