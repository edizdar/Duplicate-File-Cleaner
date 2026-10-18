using System.Buffers;
using System.Diagnostics;
using System.Security.Cryptography;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Comparison.Hashing;

/// <summary>
/// Orchestrates multi-stage file comparison through file size grouping, partial hashing, and full cryptographic/non-cryptographic hashing.
/// </summary>
public class HashComparerService : IFileComparer
{
    private readonly int _maxDegreeOfParallelism;

    /// <summary>
    /// Initializes a new instance of the <see cref="HashComparerService"/> class.
    /// </summary>
    /// <param name="maxDegreeOfParallelism">Optional maximum concurrent file I/O operations (defaults to system CPU count clamped between 2 and 8).</param>
    public HashComparerService(int? maxDegreeOfParallelism = null)
    {
        _maxDegreeOfParallelism = maxDegreeOfParallelism ?? Math.Clamp(Environment.ProcessorCount, 2, 8);
    }

    /// <inheritdoc />
    public async Task<IEnumerable<DuplicateGroup>> CompareAsync(
        IEnumerable<ScannedFile> files,
        ScanProfile profile,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(profile);

        var candidateList = files.Where(static f => f.FileSize > 0).ToList();
        if (candidateList.Count < 2)
        {
            return [];
        }

        var stopwatch = Stopwatch.StartNew();

        // -------------------------------------------------------------
        // Stage 1: Group files strictly by file size
        // -------------------------------------------------------------
        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: 0,
            TotalFiles: candidateList.Count,
            CurrentPhase: "Grouping candidate files by size",
            PercentComplete: 5.0,
            BytesProcessed: 0,
            TotalBytes: candidateList.Sum(static f => f.FileSize)));

        var sizeCandidateBuckets = candidateList
            .GroupBy(static f => f.FileSize)
            .Where(static g => g.Count() >= 2)
            .SelectMany(static g => g)
            .ToList();

        if (sizeCandidateBuckets.Count < 2)
        {
            return [];
        }

        ct.ThrowIfCancellationRequested();

        // -------------------------------------------------------------
        // Stage 2: Compute partial hashes (first 4KB + last 4KB)
        // -------------------------------------------------------------
        long partialTotalCount = sizeCandidateBuckets.Count;
        long partialProcessedCount = 0;
        using var throttle = new SemaphoreSlim(_maxDegreeOfParallelism, _maxDegreeOfParallelism);

        var partialTasks = sizeCandidateBuckets.Select(async file =>
        {
            await throttle.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(file.PartialHash))
                {
                    file.PartialHash = await XxHashProvider.ComputePartialHashAsync(file.FullPath, 4096, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // File may have been removed, locked, or inaccessible
                file.PartialHash = null;
            }
            finally
            {
                throttle.Release();
                long current = Interlocked.Increment(ref partialProcessedCount);
                if (progress != null && (current % 10 == 0 || current == partialTotalCount))
                {
                    double percent = 5.0 + (35.0 * current / partialTotalCount);
                    progress.Report(new ScanProgress(
                        CurrentFile: file.FullPath,
                        ProcessedFiles: current,
                        TotalFiles: partialTotalCount,
                        CurrentPhase: "Computing partial hashes",
                        PercentComplete: percent,
                        BytesProcessed: current * 8192,
                        TotalBytes: partialTotalCount * 8192,
                        EstimatedTimeRemaining: EstimateRemaining(stopwatch.Elapsed, current, partialTotalCount)));
                }
            }
        });

        await Task.WhenAll(partialTasks).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        // Filter files that successfully generated partial hashes and still have collision candidates
        var partialCandidateBuckets = sizeCandidateBuckets
            .Where(static f => !string.IsNullOrEmpty(f.PartialHash))
            .GroupBy(static f => (f.FileSize, f.PartialHash))
            .Where(static g => g.Count() >= 2)
            .SelectMany(static g => g)
            .ToList();

        if (partialCandidateBuckets.Count < 2)
        {
            return [];
        }

        // -------------------------------------------------------------
        // Stage 3: Compute full hashes according to profile configuration
        // -------------------------------------------------------------
        long fullTotalCount = partialCandidateBuckets.Count;
        long fullProcessedCount = 0;
        long totalBytesToProcess = partialCandidateBuckets.Sum(static f => f.FileSize);
        long processedBytes = 0;

        var fullHashTasks = partialCandidateBuckets.Select(async file =>
        {
            await throttle.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(file.Hash))
                {
                    file.Hash = await ComputeFileHashAsync(file.FullPath, profile.HashAlgorithm, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                file.Hash = null;
            }
            finally
            {
                throttle.Release();
                long current = Interlocked.Increment(ref fullProcessedCount);
                long bytes = Interlocked.Add(ref processedBytes, file.FileSize);
                if (progress != null && (current % 5 == 0 || current == fullTotalCount))
                {
                    double percent = 40.0 + (55.0 * current / fullTotalCount);
                    progress.Report(new ScanProgress(
                        CurrentFile: file.FullPath,
                        ProcessedFiles: current,
                        TotalFiles: fullTotalCount,
                        CurrentPhase: "Computing full hashes",
                        PercentComplete: percent,
                        BytesProcessed: bytes,
                        TotalBytes: totalBytesToProcess,
                        EstimatedTimeRemaining: EstimateRemaining(stopwatch.Elapsed, current, fullTotalCount)));
                }
            }
        });

        await Task.WhenAll(fullHashTasks).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        // -------------------------------------------------------------
        // Stage 4: Form final DuplicateGroups
        // -------------------------------------------------------------
        var duplicateGroups = new List<DuplicateGroup>();

        var matchingGroups = partialCandidateBuckets
            .Where(static f => !string.IsNullOrEmpty(f.Hash))
            .GroupBy(static f => (f.FileSize, f.Hash!))
            .Where(static g => g.Count() >= 2);

        foreach (var group in matchingGroups)
        {
            var filesInGroup = group.ToList();
            var duplicateGroup = new DuplicateGroup(filesInGroup, ComparisonMethod.Content, 100.0)
            {
                Representative = filesInGroup[0]
            };
            duplicateGroups.Add(duplicateGroup);
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: fullTotalCount,
            TotalFiles: fullTotalCount,
            CurrentPhase: "Hashing comparison completed",
            PercentComplete: 100.0,
            BytesProcessed: totalBytesToProcess,
            TotalBytes: totalBytesToProcess,
            EstimatedTimeRemaining: TimeSpan.Zero));

        return duplicateGroups;
    }

    private static async Task<string> ComputeFileHashAsync(string filePath, HashAlgorithmType algorithm, CancellationToken ct)
    {
        return algorithm switch
        {
            HashAlgorithmType.XxHash3 => await XxHashProvider.ComputeHashAsync(filePath, ct).ConfigureAwait(false),
            HashAlgorithmType.Blake3 => await Blake3Provider.ComputeHashAsync(filePath, ct).ConfigureAwait(false),
            HashAlgorithmType.SHA256 => await ComputeSha256Async(filePath, ct).ConfigureAwait(false),
            HashAlgorithmType.MD5 => await ComputeMd5Async(filePath, ct).ConfigureAwait(false),
            _ => await XxHashProvider.ComputeHashAsync(filePath, ct).ConfigureAwait(false)
        };
    }

    private static async Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            BufferSize = 81920
        };

        await using var stream = new FileStream(filePath, options);
        using var sha256 = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);

        try
        {
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(0, 81920), ct).ConfigureAwait(false)) > 0)
            {
                sha256.AppendData(buffer.AsSpan(0, read));
            }

            return Convert.ToHexString(sha256.GetHashAndReset()).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static async Task<string> ComputeMd5Async(string filePath, CancellationToken ct)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan,
            BufferSize = 81920
        };

        await using var stream = new FileStream(filePath, options);
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(81920);

        try
        {
            int read;
            while ((read = await stream.ReadAsync(buffer.AsMemory(0, 81920), ct).ConfigureAwait(false)) > 0)
            {
                md5.AppendData(buffer.AsSpan(0, read));
            }

            return Convert.ToHexString(md5.GetHashAndReset()).ToLowerInvariant();
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    private static TimeSpan? EstimateRemaining(TimeSpan elapsed, long processed, long total)
    {
        if (processed <= 0 || total <= processed)
        {
            return TimeSpan.Zero;
        }

        double ticksPerItem = elapsed.Ticks / (double)processed;
        long remainingItems = total - processed;
        return TimeSpan.FromTicks((long)(ticksPerItem * remainingItems));
    }
}
