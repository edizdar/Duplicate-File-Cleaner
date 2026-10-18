using System.Collections.Concurrent;
using DuplicateSlayer.Core.Models;
using SharpCompress.Archives;
using SharpCompress.Common;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Scans compressed archive files (ZIP, 7Z, RAR, TAR, GZ, TGZ) using SharpCompress,
/// extracting entry metadata without full file decompression and supporting nested archives up to 2 levels deep.
/// </summary>
public class ArchiveScanner : IArchiveScanner
{
    private const int MaxNestingDepth = 2;
    private const long MaxNestedArchiveMemoryBytes = 50 * 1024 * 1024; // 50 MB memory safety ceiling

    private static readonly HashSet<string> SupportedArchiveExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".7z", ".rar", ".tar", ".gz", ".tgz", ".bz2", ".xz", ".tbz2"
    };

    /// <inheritdoc/>
    public bool IsArchiveFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        string ext = Path.GetExtension(filePath);
        return SupportedArchiveExtensions.Contains(ext);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScannedFile>> ScanArchiveAsync(
        string archivePath,
        ScanProfile? profile = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(archivePath) || !File.Exists(archivePath))
        {
            return [];
        }

        var results = new List<ScannedFile>();
        await ScanArchiveInternalAsync(archivePath, archivePath, results, profile, currentDepth: 0, ct).ConfigureAwait(false);
        return results;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ScannedFile>> ScanArchivesAsync(
        IEnumerable<string> archivePaths,
        ScanProfile? profile = null,
        IProgress<ScanProgress>? progress = null,
        CancellationToken ct = default)
    {
        var archivesList = archivePaths.Where(IsArchiveFile).ToList();
        if (archivesList.Count == 0)
        {
            return [];
        }

        var aggregatedResults = new ConcurrentBag<ScannedFile>();
        long processed = 0;
        long total = archivesList.Count;

        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2),
            CancellationToken = ct
        };

        await Parallel.ForEachAsync(archivesList, parallelOptions, async (path, token) =>
        {
            try
            {
                var files = await ScanArchiveAsync(path, profile, token).ConfigureAwait(false);
                foreach (var file in files)
                {
                    aggregatedResults.Add(file);
                }
            }
            catch (Exception)
            {
                // Gracefully continue past unreadable archives
            }
            finally
            {
                long current = Interlocked.Increment(ref processed);
                progress?.Report(new ScanProgress(
                    CurrentFile: path,
                    ProcessedFiles: current,
                    TotalFiles: total,
                    CurrentPhase: "Scanning Archives",
                    PercentComplete: Math.Round((double)current / total * 100.0, 1)));
            }
        }).ConfigureAwait(false);

        return aggregatedResults;
    }

    private async Task ScanArchiveInternalAsync(
        string physicalArchivePath,
        string displayPrefix,
        List<ScannedFile> targetList,
        ScanProfile? profile,
        int currentDepth,
        CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        try
        {
            using var archive = ArchiveFactory.OpenArchive(physicalArchivePath);
            await ProcessArchiveEntriesAsync(archive, displayPrefix, targetList, profile, currentDepth, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is ArchiveException or CryptographicException or InvalidOperationException or IOException)
        {
            // Skip corrupted or password protected archives gracefully
        }
    }

    private async Task ProcessArchiveEntriesAsync(
        IArchive archive,
        string displayPrefix,
        List<ScannedFile> targetList,
        ScanProfile? profile,
        int currentDepth,
        CancellationToken ct)
    {
        foreach (var entry in archive.Entries)
        {
            ct.ThrowIfCancellationRequested();

            if (entry.IsDirectory)
            {
                continue;
            }

            string entryKey = entry.Key ?? string.Empty;
            if (string.IsNullOrWhiteSpace(entryKey))
            {
                continue;
            }

            // Normalize path separators inside archive key
            string normalizedKey = entryKey.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            string virtualFullPath = $"{displayPrefix}!{normalizedKey}";
            string fileName = Path.GetFileName(normalizedKey);
            string extension = Path.GetExtension(normalizedKey);
            long fileSize = entry.Size;
            DateTime modified = entry.LastModifiedTime ?? DateTime.UtcNow;
            DateTime created = entry.CreatedTime ?? modified;

            // Check if this is a nested archive and we haven't reached depth limit
            if (currentDepth < MaxNestingDepth && IsArchiveFile(normalizedKey) && !entry.IsEncrypted && fileSize <= MaxNestedArchiveMemoryBytes && fileSize > 0)
            {
                try
                {
                    await using var entryStream = entry.OpenEntryStream();
                    using var memoryStream = new MemoryStream();
                    await entryStream.CopyToAsync(memoryStream, ct).ConfigureAwait(false);
                    memoryStream.Position = 0;

                    using var nestedArchive = ArchiveFactory.OpenArchive(memoryStream);
                    await ProcessArchiveEntriesAsync(nestedArchive, virtualFullPath, targetList, profile, currentDepth + 1, ct).ConfigureAwait(false);
                }
                catch (Exception)
                {
                    // Failed to read nested archive, still record entry itself
                    AddEntryIfMatching(virtualFullPath, fileName, extension, displayPrefix, fileSize, created, modified, targetList, profile);
                }
                continue;
            }

            AddEntryIfMatching(virtualFullPath, fileName, extension, displayPrefix, fileSize, created, modified, targetList, profile);
        }
    }

    private static void AddEntryIfMatching(
        string virtualFullPath,
        string fileName,
        string extension,
        string displayPrefix,
        long fileSize,
        DateTime created,
        DateTime modified,
        List<ScannedFile> targetList,
        ScanProfile? profile)
    {
        if (profile != null)
        {
            if (!FileFilterService.MatchesExtensionFilter(extension, profile.IncludeExtensions, profile.ExcludeExtensions))
            {
                return;
            }

            if (!FileFilterService.MatchesSizeFilter(fileSize, profile.MinFileSize, profile.MaxFileSize))
            {
                return;
            }

            if (!FileFilterService.MatchesDateFilter(modified, profile.MinDate, profile.MaxDate))
            {
                return;
            }
        }

        var scannedFile = new ScannedFile(virtualFullPath, fileSize, created, modified)
        {
            FileName = fileName,
            Extension = extension,
            DirectoryPath = displayPrefix
        };

        targetList.Add(scannedFile);
    }
}
