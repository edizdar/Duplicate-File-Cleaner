using System.Collections.Concurrent;
using System.Diagnostics;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// High-performance file scanner implementing <see cref="IFileScanner"/>.
/// Discovers and enumerates files across storage locations, applies profile filters,
/// executes parallel metadata extraction with smart file ordering, and gracefully handles access constraints.
/// </summary>
public class FileScanner : IFileScanner
{
    private readonly IArchiveScanner? _archiveScanner;
    private readonly ConcurrentBag<string> _skippedPaths = new();

    /// <summary>
    /// Gets or sets the maximum degree of parallelism used for concurrent file operations.
    /// Defaults to the number of logical processor cores.
    /// </summary>
    public int MaxDegreeOfParallelism { get; set; } = Math.Max(1, Environment.ProcessorCount);

    /// <summary>
    /// Gets a collection of file or directory paths that were skipped during the last scan due to access restrictions or I/O errors.
    /// </summary>
    public IReadOnlyList<string> SkippedPaths => _skippedPaths.ToArray();

    /// <summary>
    /// Initializes a new instance of the <see cref="FileScanner"/> class.
    /// </summary>
    /// <param name="archiveScanner">Optional archive scanner for scanning inside compressed files when enabled.</param>
    /// <param name="maxDegreeOfParallelism">Optional maximum concurrency limit. If not specified or &lt;= 0, defaults to processor count.</param>
    public FileScanner(IArchiveScanner? archiveScanner = null, int maxDegreeOfParallelism = 0)
    {
        _archiveScanner = archiveScanner ?? new ArchiveScanner();
        if (maxDegreeOfParallelism > 0)
        {
            MaxDegreeOfParallelism = maxDegreeOfParallelism;
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScannedFile>> ScanAsync(
        ScanProfile profile,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(profile);

        _skippedPaths.Clear();

        if (profile.SearchPaths == null || profile.SearchPaths.Count == 0)
        {
            return [];
        }

        var candidateFiles = new List<FileInfo>();
        var archiveCandidates = new List<string>();
        var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var visitedDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // -------------------------------------------------------------
        // Step 1: Discover directory entries safely
        // -------------------------------------------------------------
        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: 0,
            TotalFiles: 0,
            CurrentPhase: "Discovering directories...",
            PercentComplete: 0.0));

        foreach (var rootPath in profile.SearchPaths)
        {
            ct.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
            {
                continue;
            }

            if (FileFilterService.IsPathExcluded(rootPath, profile.ExcludePaths))
            {
                continue;
            }

            DiscoverFilesRecursively(rootPath, profile, candidateFiles, archiveCandidates, seenFiles, visitedDirs, ct);
        }

        ct.ThrowIfCancellationRequested();

        // -------------------------------------------------------------
        // Step 2: Smart ordering (smaller files first)
        // -------------------------------------------------------------
        // Ordering smaller files first yields faster initial candidate grouping and eliminates non-matches earlier
        candidateFiles.Sort(static (a, b) => a.Length.CompareTo(b.Length));

        long totalFiles = candidateFiles.Count;
        long totalBytes = 0;
        foreach (var fi in candidateFiles)
        {
            totalBytes += fi.Length;
        }

        var results = new ConcurrentBag<ScannedFile>();
        long processedFiles = 0;
        long processedBytes = 0;
        var stopwatch = Stopwatch.StartNew();
        long lastReportTicks = 0;
        const long reportIntervalTicks = TimeSpan.TicksPerMillisecond * 50; // Throttle UI notifications to 50ms

        // -------------------------------------------------------------
        // Step 3: Parallel processing & ScannedFile object creation
        // -------------------------------------------------------------
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = MaxDegreeOfParallelism,
            CancellationToken = ct
        };

        await Parallel.ForEachAsync(candidateFiles, parallelOptions, (fileInfo, token) =>
        {
            token.ThrowIfCancellationRequested();

            try
            {
                var scannedFile = new ScannedFile(
                    fileInfo.FullName,
                    fileInfo.Length,
                    fileInfo.CreationTimeUtc,
                    fileInfo.LastWriteTimeUtc)
                {
                    FileName = fileInfo.Name,
                    Extension = fileInfo.Extension,
                    DirectoryPath = fileInfo.DirectoryName ?? string.Empty
                };

                results.Add(scannedFile);

                long currentProcessed = Interlocked.Increment(ref processedFiles);
                long currentBytes = Interlocked.Add(ref processedBytes, fileInfo.Length);

                long now = stopwatch.ElapsedTicks;
                if (now - Interlocked.Read(ref lastReportTicks) > reportIntervalTicks || currentProcessed == totalFiles)
                {
                    Interlocked.Exchange(ref lastReportTicks, now);

                    double elapsedSeconds = stopwatch.Elapsed.TotalSeconds;
                    TimeSpan? eta = null;
                    if (elapsedSeconds > 0.5 && currentProcessed > 0 && currentProcessed < totalFiles)
                    {
                        double rate = currentProcessed / elapsedSeconds;
                        long remainingFiles = totalFiles - currentProcessed;
                        eta = TimeSpan.FromSeconds(remainingFiles / rate);
                    }

                    double percent = totalFiles > 0
                        ? Math.Round((double)currentProcessed / totalFiles * 100.0, 1)
                        : 100.0;

                    progress?.Report(new ScanProgress(
                        CurrentFile: fileInfo.FullName,
                        ProcessedFiles: currentProcessed,
                        TotalFiles: totalFiles,
                        CurrentPhase: "Scanning files",
                        PercentComplete: percent,
                        BytesProcessed: currentBytes,
                        TotalBytes: totalBytes,
                        EstimatedTimeRemaining: eta));
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
            {
                _skippedPaths.Add(fileInfo.FullName);
            }

            return ValueTask.CompletedTask;
        }).ConfigureAwait(false);

        // -------------------------------------------------------------
        // Step 4: Scan archives if enabled
        // -------------------------------------------------------------
        if (profile.IncludeArchives && _archiveScanner != null && archiveCandidates.Count > 0)
        {
            ct.ThrowIfCancellationRequested();

            progress?.Report(new ScanProgress(
                CurrentFile: string.Empty,
                ProcessedFiles: processedFiles,
                TotalFiles: totalFiles + archiveCandidates.Count,
                CurrentPhase: "Scanning archive contents...",
                PercentComplete: 95.0));

            var archiveEntries = await _archiveScanner.ScanArchivesAsync(archiveCandidates, profile, progress, ct).ConfigureAwait(false);
            foreach (var entry in archiveEntries)
            {
                results.Add(entry);
            }
        }

        // Final progress report indicating 100% completion
        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: results.Count,
            TotalFiles: results.Count,
            CurrentPhase: "Scan complete",
            PercentComplete: 100.0,
            BytesProcessed: processedBytes,
            TotalBytes: totalBytes,
            EstimatedTimeRemaining: TimeSpan.Zero));

        return results;
    }

    private void DiscoverFilesRecursively(
        string rootPath,
        ScanProfile profile,
        List<FileInfo> candidateFiles,
        List<string> archiveCandidates,
        HashSet<string> seenFiles,
        HashSet<string> visitedDirs,
        CancellationToken ct)
    {
        var dirQueue = new Queue<string>();
        string normalizedRoot = Path.GetFullPath(rootPath);
        if (visitedDirs.Add(normalizedRoot))
        {
            dirQueue.Enqueue(normalizedRoot);
        }

        while (dirQueue.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            string currentDir = dirQueue.Dequeue();

            // Enumerate files in current directory
            IEnumerable<string>? fileEntries = null;
            try
            {
                fileEntries = Directory.EnumerateFiles(currentDir, "*", SearchOption.TopDirectoryOnly);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or DirectoryNotFoundException or PathTooLongException or IOException or System.Security.SecurityException)
            {
                _skippedPaths.Add(currentDir);
                continue;
            }

            if (fileEntries != null)
            {
                foreach (var filePath in fileEntries)
                {
                    ct.ThrowIfCancellationRequested();

                    try
                    {
                        var fileInfo = new FileInfo(filePath);
                        if (!fileInfo.Exists)
                        {
                            continue;
                        }

                        if (!seenFiles.Add(fileInfo.FullName))
                        {
                            continue;
                        }

                        // Check if this is an archive candidate
                        if (profile.IncludeArchives && _archiveScanner != null && _archiveScanner.IsArchiveFile(filePath))
                        {
                            archiveCandidates.Add(filePath);
                        }

                        // Evaluate profile filter constraints
                        if (FileFilterService.ShouldInclude(fileInfo, profile))
                        {
                            candidateFiles.Add(fileInfo);
                        }
                    }
                    catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
                    {
                        _skippedPaths.Add(filePath);
                    }
                }
            }

            // If subfolders are included, enqueue subdirectories
            if (profile.IncludeSubfolders)
            {
                IEnumerable<string>? subDirs = null;
                try
                {
                    subDirs = Directory.EnumerateDirectories(currentDir, "*", SearchOption.TopDirectoryOnly);
                }
                catch (Exception ex) when (ex is UnauthorizedAccessException or DirectoryNotFoundException or PathTooLongException or IOException or System.Security.SecurityException)
                {
                    _skippedPaths.Add(currentDir);
                    continue;
                }

                if (subDirs != null)
                {
                    foreach (var subDir in subDirs)
                    {
                        if (FileFilterService.IsPathExcluded(subDir, profile.ExcludePaths))
                        {
                            continue;
                        }

                        // Check hidden/system directory attributes and skip reparse points to avoid cycles
                        try
                        {
                            var dirInfo = new DirectoryInfo(subDir);
                            if (dirInfo.Attributes.HasFlag(FileAttributes.ReparsePoint))
                            {
                                continue;
                            }
                            if (!profile.IncludeHiddenFiles && dirInfo.Attributes.HasFlag(FileAttributes.Hidden))
                            {
                                continue;
                            }
                            if (!profile.IncludeSystemFiles && dirInfo.Attributes.HasFlag(FileAttributes.System))
                            {
                                continue;
                            }

                            if (visitedDirs.Add(dirInfo.FullName))
                            {
                                dirQueue.Enqueue(dirInfo.FullName);
                            }
                        }
                        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
                        {
                            _skippedPaths.Add(subDir);
                        }
                    }
                }
            }
        }
    }
}
