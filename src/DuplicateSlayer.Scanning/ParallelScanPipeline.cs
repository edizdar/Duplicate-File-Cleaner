using System.Diagnostics;
using System.Threading.Channels;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Orchestrates the multi-stage duplicate identification pipeline utilizing high-throughput
/// producer-consumer channels for parallel partial and full content hashing.
/// </summary>
public class ParallelScanPipeline : IParallelScanPipeline
{
    private readonly IFileScanner _fileScanner;
    private readonly int _maxDegreeOfParallelism;

    /// <summary>
    /// Initializes a new instance of the <see cref="ParallelScanPipeline"/> class.
    /// </summary>
    /// <param name="fileScanner">The file scanner service for Phase 1 file discovery.</param>
    /// <param name="maxDegreeOfParallelism">Optional maximum concurrency limit. If &lt;= 0, defaults to logical processor count.</param>
    public ParallelScanPipeline(IFileScanner? fileScanner = null, int maxDegreeOfParallelism = 0)
    {
        _fileScanner = fileScanner ?? new FileScanner();
        _maxDegreeOfParallelism = maxDegreeOfParallelism > 0
            ? maxDegreeOfParallelism
            : Math.Max(1, Environment.ProcessorCount);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<DuplicateGroup>> ExecutePipelineAsync(
        ScanProfile profile,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ct.ThrowIfCancellationRequested();

        // =========================================================================
        // Phase 1: File Discovery
        // =========================================================================
        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: 0,
            TotalFiles: 0,
            CurrentPhase: "Phase 1: File Discovery",
            PercentComplete: 0.0));

        var discoveredFilesEnum = await _fileScanner.ScanAsync(profile, progress, ct).ConfigureAwait(false);
        var discoveredFiles = discoveredFilesEnum.ToList();

        if (discoveredFiles.Count < 2)
        {
            progress?.Report(new ScanProgress(
                CurrentFile: string.Empty,
                ProcessedFiles: discoveredFiles.Count,
                TotalFiles: discoveredFiles.Count,
                CurrentPhase: "Scan complete (insufficient candidate files)",
                PercentComplete: 100.0));
            return [];
        }

        ct.ThrowIfCancellationRequested();

        // =========================================================================
        // Phase 2: Size Grouping
        // =========================================================================
        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: discoveredFiles.Count,
            TotalFiles: discoveredFiles.Count,
            CurrentPhase: "Phase 2: Size Grouping",
            PercentComplete: 25.0));

        // Group discovered files by exact size in bytes; only groups with 2+ files are candidates
        var sizeCandidateGroups = discoveredFiles
            .GroupBy(static f => f.FileSize)
            .Where(static g => g.Count() >= 2)
            .ToList();

        var sizeCandidates = sizeCandidateGroups
            .SelectMany(static g => g)
            .ToList();

        if (sizeCandidates.Count < 2)
        {
            progress?.Report(new ScanProgress(
                CurrentFile: string.Empty,
                ProcessedFiles: discoveredFiles.Count,
                TotalFiles: discoveredFiles.Count,
                CurrentPhase: "Scan complete (no size matches found)",
                PercentComplete: 100.0));
            return [];
        }

        ct.ThrowIfCancellationRequested();

        // =========================================================================
        // Phase 3: Partial Hashing (Producer-Consumer via Channels)
        // =========================================================================
        await ExecutePartialHashingPhaseAsync(sizeCandidates, profile.HashAlgorithm, progress, ct).ConfigureAwait(false);

        ct.ThrowIfCancellationRequested();

        // Filter size candidates whose partial hash matches at least one other file with the same size
        var partialCandidateGroups = sizeCandidates
            .Where(static f => !string.IsNullOrEmpty(f.PartialHash))
            .GroupBy(static f => (f.FileSize, f.PartialHash))
            .Where(static g => g.Count() >= 2)
            .ToList();

        var partialCandidates = partialCandidateGroups
            .SelectMany(static g => g)
            .ToList();

        if (partialCandidates.Count < 2)
        {
            progress?.Report(new ScanProgress(
                CurrentFile: string.Empty,
                ProcessedFiles: sizeCandidates.Count,
                TotalFiles: sizeCandidates.Count,
                CurrentPhase: "Scan complete (no partial hash matches found)",
                PercentComplete: 100.0));
            return [];
        }

        ct.ThrowIfCancellationRequested();

        // =========================================================================
        // Phase 4: Full Hashing (Producer-Consumer via Channels)
        // =========================================================================
        await ExecuteFullHashingPhaseAsync(partialCandidates, profile.HashAlgorithm, progress, ct).ConfigureAwait(false);

        ct.ThrowIfCancellationRequested();

        // =========================================================================
        // Group Duplicate Results
        // =========================================================================
        var finalDuplicateGroups = partialCandidates
            .Where(static f => !string.IsNullOrEmpty(f.Hash))
            .GroupBy(static f => (f.FileSize, f.Hash))
            .Where(static g => g.Count() >= 2)
            .Select(static group =>
            {
                var files = group.ToList();
                var duplicateGroup = new DuplicateGroup(files, ComparisonMethod.Content, 100.0);

                // Smart representative selection: prioritize earliest created file, then shortest directory depth
                var representative = files
                    .OrderBy(static f => f.CreatedDate)
                    .ThenBy(static f => f.FullPath.Length)
                    .First();

                duplicateGroup.Representative = representative;
                return duplicateGroup;
            })
            .OrderByDescending(static g => g.SpaceSaveable)
            .ThenByDescending(static g => g.FileCount)
            .ToList();

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: partialCandidates.Count,
            TotalFiles: partialCandidates.Count,
            CurrentPhase: $"Scan complete: {finalDuplicateGroups.Count} duplicate groups found",
            PercentComplete: 100.0));

        return finalDuplicateGroups;
    }

    private async Task ExecutePartialHashingPhaseAsync(
        List<ScannedFile> candidates,
        HashAlgorithmType algorithm,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        long totalCount = candidates.Count;
        long processedCount = 0;
        var stopwatch = Stopwatch.StartNew();

        var channelOptions = new BoundedChannelOptions(_maxDegreeOfParallelism * 4)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = true,
            SingleReader = false
        };

        var channel = Channel.CreateBounded<ScannedFile>(channelOptions);

        // Producer task
        var producerTask = Task.Run(async () =>
        {
            try
            {
                foreach (var file in candidates)
                {
                    ct.ThrowIfCancellationRequested();
                    await channel.Writer.WriteAsync(file, ct).ConfigureAwait(false);
                }
            }
            finally
            {
                channel.Writer.Complete();
            }
        }, ct);

        // Consumer workers
        var consumerTasks = Enumerable.Range(0, _maxDegreeOfParallelism).Select(_ => Task.Run(async () =>
        {
            while (await channel.Reader.WaitToReadAsync(ct).ConfigureAwait(false))
            {
                while (channel.Reader.TryRead(out var file))
                {
                    ct.ThrowIfCancellationRequested();

                    string? partialHash = await HashHelper.ComputePartialHashAsync(file.FullPath, algorithm, ct).ConfigureAwait(false);
                    file.PartialHash = partialHash;

                    // If file is 8KB or smaller, the partial hash already covers the entire file content
                    if (file.FileSize <= 8192 && !string.IsNullOrEmpty(partialHash))
                    {
                        file.Hash = partialHash;
                    }

                    long completed = Interlocked.Increment(ref processedCount);

                    if (completed % 50 == 0 || completed == totalCount)
                    {
                        double percent = 25.0 + Math.Round((double)completed / totalCount * 25.0, 1);
                        progress?.Report(new ScanProgress(
                            CurrentFile: file.FullPath,
                            ProcessedFiles: completed,
                            TotalFiles: totalCount,
                            CurrentPhase: "Phase 3: Partial Hashing",
                            PercentComplete: percent));
                    }
                }
            }
        }, ct)).ToArray();

        await Task.WhenAll(producerTask, Task.WhenAll(consumerTasks)).ConfigureAwait(false);
    }

    private async Task ExecuteFullHashingPhaseAsync(
        List<ScannedFile> candidates,
        HashAlgorithmType algorithm,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        // Files <= 8KB already have their full hash set from Phase 3
        var filesNeedingHash = candidates
            .Where(static f => string.IsNullOrEmpty(f.Hash))
            .ToList();

        long totalFiles = candidates.Count;
        long processedFiles = candidates.Count - filesNeedingHash.Count;
        long totalBytesToRead = filesNeedingHash.Sum(static f => f.FileSize);
        long cumulativeBytesRead = 0;

        if (filesNeedingHash.Count == 0)
        {
            return;
        }

        var channelOptions = new BoundedChannelOptions(_maxDegreeOfParallelism * 4)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleWriter = true,
            SingleReader = false
        };

        var channel = Channel.CreateBounded<ScannedFile>(channelOptions);

        // Producer task
        var producerTask = Task.Run(async () =>
        {
            try
            {
                foreach (var file in filesNeedingHash)
                {
                    ct.ThrowIfCancellationRequested();
                    await channel.Writer.WriteAsync(file, ct).ConfigureAwait(false);
                }
            }
            finally
            {
                channel.Writer.Complete();
            }
        }, ct);

        // Consumer workers
        var consumerTasks = Enumerable.Range(0, _maxDegreeOfParallelism).Select(_ => Task.Run(async () =>
        {
            while (await channel.Reader.WaitToReadAsync(ct).ConfigureAwait(false))
            {
                while (channel.Reader.TryRead(out var file))
                {
                    ct.ThrowIfCancellationRequested();

                    string? fullHash = await HashHelper.ComputeFullHashAsync(
                        file.FullPath,
                        algorithm,
                        bytesReadCallback: delta => Interlocked.Add(ref cumulativeBytesRead, delta),
                        ct).ConfigureAwait(false);

                    file.Hash = fullHash;

                    long completed = Interlocked.Increment(ref processedFiles);

                    if (completed % 10 == 0 || completed == totalFiles)
                    {
                        double percent = 50.0 + Math.Round((double)completed / totalFiles * 50.0, 1);
                        progress?.Report(new ScanProgress(
                            CurrentFile: file.FullPath,
                            ProcessedFiles: completed,
                            TotalFiles: totalFiles,
                            CurrentPhase: "Phase 4: Full Hashing",
                            PercentComplete: percent,
                            BytesProcessed: Interlocked.Read(ref cumulativeBytesRead),
                            TotalBytes: totalBytesToRead));
                    }
                }
            }
        }, ct)).ToArray();

        await Task.WhenAll(producerTask, Task.WhenAll(consumerTasks)).ConfigureAwait(false);
    }
}
