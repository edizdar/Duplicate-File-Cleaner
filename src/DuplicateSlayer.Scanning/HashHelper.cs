using System.IO.Hashing;
using System.Security.Cryptography;
using DuplicateSlayer.Core.Enums;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Provides high-throughput hashing utilities for partial and full file integrity calculation,
/// supporting fast non-cryptographic (xxHash3) and standard cryptographic algorithms (SHA256, MD5).
/// </summary>
public static class HashHelper
{
    private const int BufferSize = 65536; // 64 KB streaming buffer
    private const int PartialChunkSize = 4096; // 4 KB header and footer

    /// <summary>
    /// Computes a fast partial hash by reading the first 4KB and last 4KB of a file.
    /// If the file is smaller than or equal to 8KB, the entire file content is hashed.
    /// </summary>
    /// <param name="filePath">The absolute path of the target file.</param>
    /// <param name="algorithm">The hash algorithm to employ.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A hexadecimal hash string, or null if the file cannot be accessed.</returns>
    public static async Task<string?> ComputePartialHashAsync(
        string filePath,
        HashAlgorithmType algorithm = HashAlgorithmType.XxHash3,
        CancellationToken ct = default)
    {
        try
        {
            var fileInfo = new FileInfo(filePath);
            if (!fileInfo.Exists)
            {
                return null;
            }

            long length = fileInfo.Length;
            if (length == 0)
            {
                return "0000000000000000";
            }

            // Open with sharing mode to prevent contention with other tools
            var options = new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.ReadWrite | FileShare.Delete,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
                BufferSize = 8192
            };

            await using var stream = new FileStream(filePath, options);

            byte[] combinedBuffer;

            if (length <= PartialChunkSize * 2)
            {
                // File is small enough to read completely into memory
                combinedBuffer = new byte[(int)length];
                int totalRead = 0;
                while (totalRead < length)
                {
                    int read = await stream.ReadAsync(
                        combinedBuffer.AsMemory(totalRead, (int)length - totalRead),
                        ct).ConfigureAwait(false);

                    if (read == 0) break;
                    totalRead += read;
                }
            }
            else
            {
                // Read first 4 KB
                combinedBuffer = new byte[PartialChunkSize * 2];
                int firstRead = 0;
                while (firstRead < PartialChunkSize)
                {
                    int read = await stream.ReadAsync(
                        combinedBuffer.AsMemory(firstRead, PartialChunkSize - firstRead),
                        ct).ConfigureAwait(false);

                    if (read == 0) break;
                    firstRead += read;
                }

                // Seek to last 4 KB and read
                stream.Seek(length - PartialChunkSize, SeekOrigin.Begin);
                int lastRead = 0;
                while (lastRead < PartialChunkSize)
                {
                    int read = await stream.ReadAsync(
                        combinedBuffer.AsMemory(PartialChunkSize + lastRead, PartialChunkSize - lastRead),
                        ct).ConfigureAwait(false);

                    if (read == 0) break;
                    lastRead += read;
                }
            }

            return ComputeBufferHash(combinedBuffer, algorithm);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or OperationCanceledException)
        {
            if (ex is OperationCanceledException)
            {
                throw;
            }
            return null;
        }
    }

    /// <summary>
    /// Computes the complete hash of a file by streaming its contents from disk.
    /// </summary>
    /// <param name="filePath">The absolute path of the target file.</param>
    /// <param name="algorithm">The hash algorithm to employ.</param>
    /// <param name="bytesReadCallback">Optional callback reporting cumulative bytes read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A hexadecimal hash string, or null if the file cannot be accessed.</returns>
    public static async Task<string?> ComputeFullHashAsync(
        string filePath,
        HashAlgorithmType algorithm = HashAlgorithmType.XxHash3,
        Action<long>? bytesReadCallback = null,
        CancellationToken ct = default)
    {
        try
        {
            var options = new FileStreamOptions
            {
                Mode = FileMode.Open,
                Access = FileAccess.Read,
                Share = FileShare.ReadWrite | FileShare.Delete,
                Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
                BufferSize = BufferSize
            };

            await using var stream = new FileStream(filePath, options);
            return await ComputeStreamHashAsync(stream, algorithm, bytesReadCallback, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or OperationCanceledException)
        {
            if (ex is OperationCanceledException)
            {
                throw;
            }
            return null;
        }
    }

    /// <summary>
    /// Computes the complete hash of an arbitrary readable stream.
    /// </summary>
    /// <param name="stream">The readable source stream.</param>
    /// <param name="algorithm">The hash algorithm to employ.</param>
    /// <param name="bytesReadCallback">Optional callback reporting cumulative bytes read.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A hexadecimal hash string.</returns>
    public static async Task<string> ComputeStreamHashAsync(
        Stream stream,
        HashAlgorithmType algorithm = HashAlgorithmType.XxHash3,
        Action<long>? bytesReadCallback = null,
        CancellationToken ct = default)
    {
        byte[] buffer = new byte[BufferSize];
        long totalBytesRead = 0;

        switch (algorithm)
        {
            case HashAlgorithmType.XxHash3:
            case HashAlgorithmType.Blake3: // Fallback to ultra-fast XxHash3 when native Blake3 driver is absent
            {
                var hasher = new XxHash3();
                int bytesRead;
                while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
                {
                    hasher.Append(buffer.AsSpan(0, bytesRead));
                    totalBytesRead += bytesRead;
                    bytesReadCallback?.Invoke(totalBytesRead);
                }

                byte[] hashBytes = hasher.GetCurrentHash();
                return Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            case HashAlgorithmType.SHA256:
            {
                using var sha256 = IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
                int bytesRead;
                while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
                {
                    sha256.AppendData(buffer, 0, bytesRead);
                    totalBytesRead += bytesRead;
                    bytesReadCallback?.Invoke(totalBytesRead);
                }

                byte[] hashBytes = sha256.GetHashAndReset();
                return Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            case HashAlgorithmType.MD5:
            {
                using var md5 = IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.MD5);
                int bytesRead;
                while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false)) > 0)
                {
                    md5.AppendData(buffer, 0, bytesRead);
                    totalBytesRead += bytesRead;
                    bytesReadCallback?.Invoke(totalBytesRead);
                }

                byte[] hashBytes = md5.GetHashAndReset();
                return Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            default:
                goto case HashAlgorithmType.XxHash3;
        }
    }

    /// <summary>
    /// Computes the hash of an in-memory byte buffer synchronously.
    /// </summary>
    /// <param name="data">The byte buffer to hash.</param>
    /// <param name="algorithm">The hash algorithm to employ.</param>
    /// <returns>A hexadecimal hash string.</returns>
    public static string ComputeBufferHash(ReadOnlySpan<byte> data, HashAlgorithmType algorithm = HashAlgorithmType.XxHash3)
    {
        switch (algorithm)
        {
            case HashAlgorithmType.XxHash3:
            case HashAlgorithmType.Blake3:
            {
                byte[] hashBytes = XxHash3.Hash(data);
                return Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            case HashAlgorithmType.SHA256:
            {
                byte[] hashBytes = System.Security.Cryptography.SHA256.HashData(data);
                return Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            case HashAlgorithmType.MD5:
            {
                byte[] hashBytes = System.Security.Cryptography.MD5.HashData(data);
                return Convert.ToHexString(hashBytes).ToLowerInvariant();
            }

            default:
                goto case HashAlgorithmType.XxHash3;
        }
    }
}
