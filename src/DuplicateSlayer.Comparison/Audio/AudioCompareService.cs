using System.Collections.Concurrent;
using System.Diagnostics;
using DuplicateSlayer.Comparison.Hashing;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Comparison.Audio;

/// <summary>
/// Orchestrates audio deduplication through metadata tag analysis, acoustic property evaluation, and fuzzy matching.
/// </summary>
public class AudioCompareService : IFileComparer
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".wma", ".opus", ".alac", ".aiff"
    };

    private readonly TagCompareService _tagComparer;
    private readonly int _maxDegreeOfParallelism;

    /// <summary>
    /// Initializes a new instance of the <see cref="AudioCompareService"/> class.
    /// </summary>
    /// <param name="tagComparer">Optional custom tag comparison service.</param>
    /// <param name="maxDegreeOfParallelism">Optional concurrency limit for reading audio headers.</param>
    public AudioCompareService(TagCompareService? tagComparer = null, int? maxDegreeOfParallelism = null)
    {
        _tagComparer = tagComparer ?? new TagCompareService();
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

        var audioFiles = files
            .Where(f => SupportedExtensions.Contains(f.Extension))
            .ToList();

        if (audioFiles.Count < 2)
        {
            return [];
        }

        var stopwatch = Stopwatch.StartNew();
        double threshold = profile.AudioSimilarityThreshold > 0 ? profile.AudioSimilarityThreshold : 85.0;

        // -------------------------------------------------------------
        // Step 1: Extract Audio Metadata & Acoustic Fingerprints in Parallel
        // -------------------------------------------------------------
        long totalCount = audioFiles.Count;
        long processedCount = 0;
        using var throttle = new SemaphoreSlim(_maxDegreeOfParallelism, _maxDegreeOfParallelism);

        var tagLookup = new ConcurrentDictionary<Guid, AudioTagInfo>();
        var fpLookup = new ConcurrentDictionary<Guid, AcousticFingerprint>();

        var extractionTasks = audioFiles.Select(async file =>
        {
            await throttle.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();

                var tagInfo = await Task.Run(() => TagCompareService.ExtractTagInfo(file.FullPath), ct).ConfigureAwait(false);
                if (tagInfo != null)
                {
                    file.AudioBitrate = tagInfo.Bitrate;
                    file.MediaDuration = tagInfo.Duration;
                    tagLookup[file.Id] = tagInfo;
                }

                // Compute format/bitrate/tag-independent acoustic fingerprint
                var fp = await Task.Run(() => AcousticFingerprintService.ComputeFingerprint(file.FullPath, ct), ct).ConfigureAwait(false);
                if (fp != null)
                {
                    fpLookup[file.Id] = fp;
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
                if (progress != null && (current % 10 == 0 || current == totalCount))
                {
                    double percent = (60.0 * current) / totalCount;
                    progress.Report(new ScanProgress(
                        CurrentFile: file.FullPath,
                        ProcessedFiles: current,
                        TotalFiles: totalCount,
                        CurrentPhase: "Extracting audio metadata and acoustic fingerprints",
                        PercentComplete: percent,
                        BytesProcessed: current,
                        TotalBytes: totalCount,
                        EstimatedTimeRemaining: EstimateRemaining(stopwatch.Elapsed, current, totalCount)));
                }
            }
        });

        await Task.WhenAll(extractionTasks).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        // -------------------------------------------------------------
        // Step 2: Compare Audio Files (Acoustic Fingerprint + Safe Tag Fallback)
        // -------------------------------------------------------------
        var validFiles = audioFiles
            .Where(f => fpLookup.ContainsKey(f.Id) || tagLookup.ContainsKey(f.Id))
            .ToList();
        if (validFiles.Count < 2)
        {
            return [];
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: validFiles.Count,
            TotalFiles: totalCount,
            CurrentPhase: "Matching audio acoustic fingerprints and tags",
            PercentComplete: 65.0,
            BytesProcessed: validFiles.Count,
            TotalBytes: totalCount));

        var dsu = new DisjointSet(validFiles.Count);
        var similarityScores = new ConcurrentDictionary<(int, int), double>();

        for (int i = 0; i < validFiles.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            tagLookup.TryGetValue(validFiles[i].Id, out var tagA);
            fpLookup.TryGetValue(validFiles[i].Id, out var fpA);

            for (int j = i + 1; j < validFiles.Count; j++)
            {
                tagLookup.TryGetValue(validFiles[j].Id, out var tagB);
                fpLookup.TryGetValue(validFiles[j].Id, out var fpB);

                // Quick duration rejection when both durations are known
                if (tagA != null && tagB != null && tagA.Duration > TimeSpan.Zero && tagB.Duration > TimeSpan.Zero)
                {
                    double durationDiff = Math.Abs((tagA.Duration - tagB.Duration).TotalSeconds);
                    if (durationDiff > _tagComparer.MaxDurationToleranceSeconds)
                    {
                        continue;
                    }
                }

                double score = 0.0;

                // Primary: Format-, bitrate-, and tag-independent acoustic fingerprint comparison
                if (fpA != null && fpB != null)
                {
                    // Acoustic fingerprint bit-agreement threshold: random audio averages ~50%,
                    // same audio across MP3/FLAC/WAV/bitrate changes typically scores 72%-100%.
                    double acousticSim = AcousticFingerprintService.Compare(fpA, fpB);
                    double acousticThreshold = Math.Clamp(threshold - 12.0, 68.0, 90.0);
                    if (acousticSim >= acousticThreshold)
                    {
                        score = acousticSim;
                    }
                }
                else if (tagA != null && tagB != null)
                {
                    // Fallback: Safe metadata tag comparison (returns 0.0 for untagged files)
                    double tagSim = _tagComparer.CompareTags(tagA, tagB);
                    if (tagSim >= threshold)
                    {
                        score = tagSim;
                    }
                }

                if (score > 0.0)
                {
                    dsu.Union(i, j);
                    similarityScores[(i, j)] = score;
                }
            }
        }

        // -------------------------------------------------------------
        // Step 3: Form Duplicate Groups
        // -------------------------------------------------------------
        var clusters = new Dictionary<int, List<int>>();
        for (int i = 0; i < validFiles.Count; i++)
        {
            int root = dsu.Find(i);
            if (!clusters.TryGetValue(root, out var list))
            {
                list = [];
                clusters[root] = list;
            }
            list.Add(i);
        }

        var duplicateGroups = new List<DuplicateGroup>();

        foreach (var cluster in clusters.Values.Where(c => c.Count >= 2))
        {
            var clusterFiles = cluster.Select(idx => validFiles[idx]).ToList();

            double groupSimilarity = threshold;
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

            // Representative: file with highest audio bitrate (or largest file size)
            var representative = clusterFiles
                .OrderByDescending(f => f.AudioBitrate ?? 0)
                .ThenByDescending(f => f.FileSize)
                .First();

            var group = new DuplicateGroup(clusterFiles, ComparisonMethod.AudioTag, Math.Round(groupSimilarity, 2))
            {
                Representative = representative
            };

            duplicateGroups.Add(group);
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: totalCount,
            TotalFiles: totalCount,
            CurrentPhase: "Audio comparison complete",
            PercentComplete: 100.0,
            BytesProcessed: totalCount,
            TotalBytes: totalCount,
            EstimatedTimeRemaining: TimeSpan.Zero));

        return duplicateGroups;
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
