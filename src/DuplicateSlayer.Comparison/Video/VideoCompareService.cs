using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using DuplicateSlayer.Comparison.Audio;
using DuplicateSlayer.Comparison.Hashing;
using DuplicateSlayer.Comparison.Image;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;
using ImageMagick;

namespace DuplicateSlayer.Comparison.Video;

/// <summary>
/// Encapsulates extracted video stream metadata including duration, dimensions, and codecs.
/// </summary>
/// <param name="Duration">Total playback length.</param>
/// <param name="Width">Horizontal video resolution in pixels.</param>
/// <param name="Height">Vertical video resolution in pixels.</param>
/// <param name="CodecDescription">Description of primary video/audio codecs.</param>
public sealed record VideoMetadata(
    TimeSpan Duration,
    int Width,
    int Height,
    string CodecDescription);

/// <summary>
/// Orchestrates video comparison using multi-stage detection: exact binary/hash matching,
/// duration and resolution metadata matching, and extensible frame-level perceptual comparison.
/// </summary>
public class VideoCompareService : IFileComparer
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".flv", ".webm", ".m4v", ".ts", ".mpg", ".mpeg"
    };

    private readonly int _maxDegreeOfParallelism;

    /// <summary>
    /// Initializes a new instance of the <see cref="VideoCompareService"/> class.
    /// </summary>
    /// <param name="maxDegreeOfParallelism">Optional concurrency limit for metadata analysis and hashing.</param>
    public VideoCompareService(int? maxDegreeOfParallelism = null)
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

        var videoFiles = files
            .Where(f => SupportedExtensions.Contains(f.Extension))
            .ToList();

        if (videoFiles.Count < 2)
        {
            return [];
        }

        var stopwatch = Stopwatch.StartNew();
        long totalCount = videoFiles.Count;
        long processedCount = 0;
        using var throttle = new SemaphoreSlim(_maxDegreeOfParallelism, _maxDegreeOfParallelism);

        var duplicateGroups = new List<DuplicateGroup>();
        var matchedFileIds = new HashSet<Guid>();

        // -------------------------------------------------------------
        // Step 1: Exact Duplicate Matching (File Size + Fast Hash)
        // -------------------------------------------------------------
        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: 0,
            TotalFiles: totalCount,
            CurrentPhase: "Evaluating exact video matches by size and hash",
            PercentComplete: 10.0,
            BytesProcessed: 0,
            TotalBytes: totalCount));

        var sizeBuckets = videoFiles
            .Where(f => f.FileSize > 0)
            .GroupBy(f => f.FileSize)
            .Where(g => g.Count() >= 2)
            .SelectMany(g => g)
            .ToList();

        var hashTasks = sizeBuckets.Select(async file =>
        {
            await throttle.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();
                if (string.IsNullOrEmpty(file.Hash))
                {
                    file.Hash = await XxHashProvider.ComputeHashAsync(file.FullPath, ct).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                file.Hash = null;
            }
            finally
            {
                throttle.Release();
            }
        });

        await Task.WhenAll(hashTasks).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        var exactGroups = sizeBuckets
            .Where(f => !string.IsNullOrEmpty(f.Hash))
            .GroupBy(f => (f.FileSize, f.Hash!))
            .Where(g => g.Count() >= 2);

        foreach (var group in exactGroups)
        {
            var groupFiles = group.ToList();
            var duplicateGroup = new DuplicateGroup(groupFiles, ComparisonMethod.Content, 100.0)
            {
                Representative = groupFiles[0]
            };
            duplicateGroups.Add(duplicateGroup);

            foreach (var f in groupFiles)
            {
                matchedFileIds.Add(f.Id);
            }
        }

        // -------------------------------------------------------------
        // Step 2: Extract Video Metadata & Visual Keyframe Fingerprints
        // -------------------------------------------------------------
        var remainingCandidates = videoFiles.Where(f => !matchedFileIds.Contains(f.Id)).ToList();
        if (remainingCandidates.Count < 2)
        {
            return duplicateGroups;
        }

        string? ffmpegPath = AcousticFingerprintService.FindFfmpegPath();
        var metadataLookup = new ConcurrentDictionary<Guid, VideoMetadata>();
        var frameHashLookup = new ConcurrentDictionary<Guid, (ulong PHash, ulong DHash)[]>();

        var metadataTasks = remainingCandidates.Select(async file =>
        {
            await throttle.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();

                var meta = await Task.Run(() => ExtractVideoMetadata(file.FullPath), ct).ConfigureAwait(false);
                if (meta != null)
                {
                    file.MediaDuration = meta.Duration;
                    file.ImageWidth = meta.Width;
                    file.ImageHeight = meta.Height;
                    metadataLookup[file.Id] = meta;
                }

                // Extract multi-keyframe perceptual hashes via FFmpeg (cross-resolution & cross-format)
                if (ffmpegPath != null)
                {
                    double durationSec = meta?.Duration.TotalSeconds ?? 0;
                    var frameHashes = await Task.Run(
                        () => ExtractKeyframeHashes(ffmpegPath, file.FullPath, durationSec, ct), ct).ConfigureAwait(false);
                    if (frameHashes is { Length: > 0 })
                    {
                        frameHashLookup[file.Id] = frameHashes;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Inaccessible file
            }
            finally
            {
                throttle.Release();
                long current = Interlocked.Increment(ref processedCount);
                if (progress != null && (current % 5 == 0 || current == totalCount))
                {
                    double percent = 20.0 + (50.0 * current / totalCount);
                    progress.Report(new ScanProgress(
                        CurrentFile: file.FullPath,
                        ProcessedFiles: current,
                        TotalFiles: totalCount,
                        CurrentPhase: ffmpegPath != null
                            ? "Extracting video keyframes & visual hashes"
                            : "Extracting video metadata (resolution and duration)",
                        PercentComplete: percent,
                        BytesProcessed: current,
                        TotalBytes: totalCount,
                        EstimatedTimeRemaining: EstimateRemaining(stopwatch.Elapsed, current, totalCount)));
                }
            }
        });

        await Task.WhenAll(metadataTasks).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        // -------------------------------------------------------------
        // Step 3: Compare Remaining Videos by Keyframe Perceptual Hashes
        // -------------------------------------------------------------
        var validCandidates = remainingCandidates
            .Where(f => frameHashLookup.ContainsKey(f.Id) || metadataLookup.ContainsKey(f.Id))
            .ToList();
        if (validCandidates.Count < 2)
        {
            return duplicateGroups;
        }

        double threshold = profile.ImageSimilarityThreshold > 0 ? profile.ImageSimilarityThreshold : 85.0;
        var dsu = new DisjointSet(validCandidates.Count);
        var similarityScores = new ConcurrentDictionary<(int, int), double>();

        for (int i = 0; i < validCandidates.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var fileA = validCandidates[i];
            metadataLookup.TryGetValue(fileA.Id, out var metaA);
            frameHashLookup.TryGetValue(fileA.Id, out var framesA);

            for (int j = i + 1; j < validCandidates.Count; j++)
            {
                var fileB = validCandidates[j];
                metadataLookup.TryGetValue(fileB.Id, out var metaB);
                frameHashLookup.TryGetValue(fileB.Id, out var framesB);

                // Quick duration pre-filter when both durations are known (allow up to 5s trim/encoding diff)
                if (metaA != null && metaB != null && metaA.Duration > TimeSpan.Zero && metaB.Duration > TimeSpan.Zero)
                {
                    double durationDiff = Math.Abs((metaA.Duration - metaB.Duration).TotalSeconds);
                    double maxAllowedDiff = Math.Max(5.0, Math.Min(metaA.Duration.TotalSeconds, metaB.Duration.TotalSeconds) * 0.10);
                    if (durationDiff > maxAllowedDiff)
                    {
                        continue;
                    }
                }

                // Primary: True visual multi-keyframe perceptual hash comparison (cross-resolution/format/size)
                if (framesA != null && framesB != null)
                {
                    double frameScore = CompareKeyframeHashes(framesA, framesB);
                    if (frameScore >= threshold)
                    {
                        dsu.Union(i, j);
                        similarityScores[(i, j)] = frameScore;
                    }
                }
                else if (metaA != null && metaB != null)
                {
                    // Safe fallback when FFmpeg is unavailable: NEVER group unrelated videos by duration+resolution alone!
                    // Only match if base filename (ignoring extension) is identical AND duration is within 1.5 seconds.
                    string baseNameA = Path.GetFileNameWithoutExtension(fileA.FileName);
                    string baseNameB = Path.GetFileNameWithoutExtension(fileB.FileName);
                    double durationDiff = Math.Abs((metaA.Duration - metaB.Duration).TotalSeconds);
                    if (!string.IsNullOrWhiteSpace(baseNameA) &&
                        string.Equals(baseNameA, baseNameB, StringComparison.OrdinalIgnoreCase) &&
                        durationDiff <= 1.5)
                    {
                        double safeScore = Math.Max(85.0, 100.0 - (durationDiff * 5.0));
                        dsu.Union(i, j);
                        similarityScores[(i, j)] = safeScore;
                    }
                }
            }
        }

        // Form similar video duplicate groups
        var clusters = new Dictionary<int, List<int>>();
        for (int i = 0; i < validCandidates.Count; i++)
        {
            int root = dsu.Find(i);
            if (!clusters.TryGetValue(root, out var list))
            {
                list = [];
                clusters[root] = list;
            }
            list.Add(i);
        }

        foreach (var cluster in clusters.Values.Where(c => c.Count >= 2))
        {
            var clusterFiles = cluster.Select(idx => validCandidates[idx]).ToList();

            double groupSimilarity = 85.0;
            var matchedScores = new List<double>();
            for (int a = 0; a < cluster.Count; a++)
            {
                for (int b = a + 1; b < cluster.Count; b++)
                {
                    int i = Math.Min(cluster[a], cluster[b]);
                    int j = Math.Max(cluster[a], cluster[b]);
                    if (similarityScores.TryGetValue((i, j), out double score))
                    {
                        matchedScores.Add(score);
                    }
                }
            }

            if (matchedScores.Count > 0)
            {
                groupSimilarity = matchedScores.Average();
            }

            // Representative: file with highest pixel area (width * height) and file size
            var representative = clusterFiles
                .OrderByDescending(f => (f.ImageWidth ?? 0) * (f.ImageHeight ?? 0))
                .ThenByDescending(f => f.FileSize)
                .First();

            var group = new DuplicateGroup(clusterFiles, ComparisonMethod.VideoFrame, Math.Round(groupSimilarity, 2))
            {
                Representative = representative
            };

            duplicateGroups.Add(group);
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: totalCount,
            TotalFiles: totalCount,
            CurrentPhase: "Video comparison complete",
            PercentComplete: 100.0,
            BytesProcessed: totalCount,
            TotalBytes: totalCount,
            EstimatedTimeRemaining: TimeSpan.Zero));

        return duplicateGroups;
    }

    /// <summary>
    /// Extracts duration, dimensions, and codec properties from a video file using TagLibSharp.
    /// </summary>
    public static VideoMetadata? ExtractVideoMetadata(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            var duration = tagFile.Properties.Duration;
            int width = tagFile.Properties.VideoWidth;
            int height = tagFile.Properties.VideoHeight;
            string codec = tagFile.Properties.Description ?? string.Empty;

            if (duration.TotalSeconds > 0)
            {
                return new VideoMetadata(duration, width, height, codec);
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Evaluates similarity between two videos based on duration tolerance, resolution, and aspect ratio.
    /// </summary>
    public static double CalculateVideoSimilarity(VideoMetadata v1, VideoMetadata v2)
    {
        ArgumentNullException.ThrowIfNull(v1);
        ArgumentNullException.ThrowIfNull(v2);

        // 1. Duration similarity (50% weight): videos must have close duration
        double durationDiff = Math.Abs((v1.Duration - v2.Duration).TotalSeconds);
        if (durationDiff > 3.0)
        {
            return 0.0;
        }

        double durationScore = Math.Max(0.0, (1.0 - (durationDiff / 3.0)) * 50.0);

        // 2. Resolution similarity (30% weight)
        double resolutionScore = 0.0;
        if (v1.Width > 0 && v1.Height > 0 && v2.Width > 0 && v2.Height > 0)
        {
            if (v1.Width == v2.Width && v1.Height == v2.Height)
            {
                resolutionScore = 30.0;
            }
            else
            {
                // Check if aspect ratios match
                double ratio1 = (double)v1.Width / v1.Height;
                double ratio2 = (double)v2.Width / v2.Height;
                if (Math.Abs(ratio1 - ratio2) < 0.05)
                {
                    resolutionScore = 20.0;
                }
            }
        }
        else
        {
            // If resolution missing, award partial score based purely on duration
            resolutionScore = 15.0;
        }

        // 3. Codec similarity (20% weight)
        double codecScore = 10.0;
        if (!string.IsNullOrEmpty(v1.CodecDescription) && !string.IsNullOrEmpty(v2.CodecDescription))
        {
            if (string.Equals(v1.CodecDescription, v2.CodecDescription, StringComparison.OrdinalIgnoreCase))
            {
                codecScore = 20.0;
            }
        }

        return Math.Clamp(durationScore + resolutionScore + codecScore, 0.0, 100.0);
    }

    /// <summary>
    /// Compares two videos visually by extracting multi-point keyframes via FFmpeg and computing perceptual hashes.
    /// Catches duplicates across different resolutions, formats, codecs, and bitrates.
    /// </summary>
    public static Task<double> CompareKeyframesAsync(string videoPath1, string videoPath2, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            string? ffmpegPath = AcousticFingerprintService.FindFfmpegPath();
            if (ffmpegPath == null) return 0.0;

            var meta1 = ExtractVideoMetadata(videoPath1);
            var meta2 = ExtractVideoMetadata(videoPath2);
            var frames1 = ExtractKeyframeHashes(ffmpegPath, videoPath1, meta1?.Duration.TotalSeconds ?? 0, ct);
            var frames2 = ExtractKeyframeHashes(ffmpegPath, videoPath2, meta2?.Duration.TotalSeconds ?? 0, ct);

            if (frames1 == null || frames2 == null || frames1.Length == 0 || frames2.Length == 0)
            {
                return 0.0;
            }

            return CompareKeyframeHashes(frames1, frames2);
        }, ct);
    }

    /// <summary>
    /// Compares two arrays of keyframe (pHash, dHash) signatures and returns average similarity (0.0 to 100.0).
    /// </summary>
    public static double CompareKeyframeHashes((ulong PHash, ulong DHash)[] framesA, (ulong PHash, ulong DHash)[] framesB)
    {
        int count = Math.Min(framesA.Length, framesB.Length);
        if (count == 0) return 0.0;

        double total = 0.0;
        for (int i = 0; i < count; i++)
        {
            double pSim = PerceptualHasher.Similarity(framesA[i].PHash, framesB[i].PHash);
            double dSim = DifferenceHasher.Similarity(framesA[i].DHash, framesB[i].DHash);
            total += (0.60 * pSim) + (0.40 * dSim);
        }

        return total / count;
    }

    private static (ulong PHash, ulong DHash)[]? ExtractKeyframeHashes(
        string ffmpegPath,
        string filePath,
        double durationSeconds,
        CancellationToken ct)
    {
        double[] timestamps = durationSeconds >= 3.0
            ? [durationSeconds * 0.15, durationSeconds * 0.35, durationSeconds * 0.55, durationSeconds * 0.75, durationSeconds * 0.90]
            : [0.5];

        var results = new List<(ulong PHash, ulong DHash)>(timestamps.Length);

        foreach (double ts in timestamps)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                string seekArg = ts.ToString("F2", CultureInfo.InvariantCulture);
                var psi = new ProcessStartInfo
                {
                    FileName = ffmpegPath,
                    Arguments = $"-v error -ss {seekArg} -i \"{filePath}\" -frames:v 1 -vf scale=64:64 -f image2pipe -vcodec png pipe:1",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(psi);
                if (process == null) continue;

                using var ms = new MemoryStream();
                process.StandardOutput.BaseStream.CopyTo(ms);
                if (!process.WaitForExit(10000))
                {
                    try { process.Kill(true); } catch { }
                    continue;
                }

                byte[] pngBytes = ms.ToArray();
                if (pngBytes.Length < 64) continue;

                using var img = new MagickImage(pngBytes);
                ulong pHash = PerceptualHasher.ComputeHash(img);
                ulong dHash = DifferenceHasher.ComputeHash(img);
                results.Add((pHash, dHash));
            }
            catch
            {
                // Skip unreadable frame
            }
        }

        return results.Count > 0 ? results.ToArray() : null;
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

    private sealed class DisjointSet
    {
        private readonly int[] _parent;
        private readonly int[] _rank;

        public DisjointSet(int size)
        {
            _parent = new int[size];
            _rank = new int[size];
            for (int i = 0; i < size; i++)
            {
                _parent[i] = i;
            }
        }

        public int Find(int i)
        {
            if (_parent[i] == i)
            {
                return i;
            }
            return _parent[i] = Find(_parent[i]);
        }

        public void Union(int i, int j)
        {
            int rootI = Find(i);
            int rootJ = Find(j);
            if (rootI != rootJ)
            {
                if (_rank[rootI] < _rank[rootJ])
                {
                    _parent[rootI] = rootJ;
                }
                else if (_rank[rootI] > _rank[rootJ])
                {
                    _parent[rootJ] = rootI;
                }
                else
                {
                    _parent[rootJ] = rootI;
                    _rank[rootI]++;
                }
            }
        }
    }
}
