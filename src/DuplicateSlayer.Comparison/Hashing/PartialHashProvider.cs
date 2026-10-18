using System.Buffers;
using System.IO.Hashing;

namespace DuplicateSlayer.Comparison.Hashing;

/// <summary>
/// Computes ultra-fast partial hashes by sampling the head, middle, and tail of candidate files using xxHash3.
/// </summary>
public static class PartialHashProvider
{
    private const int ChunkSize = 4096; // 4 KB
    private const long ThresholdSize = ChunkSize * 3; // 12 KB

    /// <summary>
    /// Computes a fast partial hash by sampling first 4KB, middle 4KB, and last 4KB using xxHash3.
    /// If the file is smaller than 12KB, the entire file content is hashed.
    /// </summary>
    /// <param name="filePath">The absolute path to the file.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A hexadecimal string representing the computed partial hash.</returns>
    public static async Task<string> ComputePartialHashAsync(string filePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        var fileStreamOptions = new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.Asynchronous,
            BufferSize = ChunkSize
        };

        await using var stream = new FileStream(filePath, fileStreamOptions);
        return await ComputePartialHashAsync(stream, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Computes a fast partial hash of a stream by sampling first 4KB, middle 4KB, and last 4KB using xxHash3.
    /// If the stream length is smaller than 12KB, the entire stream content is hashed.
    /// </summary>
    /// <param name="stream">The seekable stream to sample.</param>
    /// <param name="ct">A token to monitor for cancellation requests.</param>
    /// <returns>A hexadecimal string representing the computed partial hash.</returns>
    public static async Task<string> ComputePartialHashAsync(Stream stream, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        long length = stream.Length;

        // If the file is smaller than 12 KB, compute full xxHash3
        if (length < ThresholdSize)
        {
            return await XxHashProvider.ComputeHashAsync(stream, ct).ConfigureAwait(false);
        }

        var hasher = new XxHash3();
        byte[] buffer = ArrayPool<byte>.Shared.Rent(ChunkSize);

        try
        {
            // 1. First 4 KB
            stream.Seek(0, SeekOrigin.Begin);
            int bytesRead = await stream.ReadAsync(buffer.AsMemory(0, ChunkSize), ct).ConfigureAwait(false);
            if (bytesRead > 0)
            {
                hasher.Append(buffer.AsSpan(0, bytesRead));
            }

            // 2. Middle 4 KB
            long middleOffset = (length - ChunkSize) / 2;
            stream.Seek(middleOffset, SeekOrigin.Begin);
            bytesRead = await stream.ReadAsync(buffer.AsMemory(0, ChunkSize), ct).ConfigureAwait(false);
            if (bytesRead > 0)
            {
                hasher.Append(buffer.AsSpan(0, bytesRead));
            }

            // 3. Last 4 KB
            stream.Seek(length - ChunkSize, SeekOrigin.Begin);
            bytesRead = await stream.ReadAsync(buffer.AsMemory(0, ChunkSize), ct).ConfigureAwait(false);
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
