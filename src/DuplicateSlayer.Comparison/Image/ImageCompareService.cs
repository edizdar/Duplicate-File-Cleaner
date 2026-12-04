using System.Collections.Concurrent;
using System.Diagnostics;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;
using ImageMagick;

namespace DuplicateSlayer.Comparison.Image;

/// <summary>
/// Orchestrates perceptual visual comparison, difference hashing, and SSIM verification across image files.
/// </summary>
public class ImageCompareService : IFileComparer
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tiff", ".tif", ".webp"
    };

    private readonly int _maxDegreeOfParallelism;
    private readonly bool _useSsimVerification;

    /// <summary>
    /// Initializes a new instance of the <see cref="ImageCompareService"/> class.
    /// </summary>
    /// <param name="maxDegreeOfParallelism">Optional concurrency limit for image decoding.</param>
    /// <param name="useSsimVerification">Whether to perform SSIM structural confirmation on perceptual matches.</param>
    public ImageCompareService(int? maxDegreeOfParallelism = null, bool useSsimVerification = false)
    {
        _maxDegreeOfParallelism = maxDegreeOfParallelism ?? Math.Clamp(Environment.ProcessorCount, 2, 8);
        _useSsimVerification = useSsimVerification;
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

        var imageFiles = files
            .Where(f => SupportedExtensions.Contains(f.Extension))
            .ToList();

        if (imageFiles.Count < 2)
        {
            return [];
        }

        var stopwatch = Stopwatch.StartNew();
        double threshold = profile.ImageSimilarityThreshold > 0 ? profile.ImageSimilarityThreshold : 90.0;

        // -------------------------------------------------------------
        // Step 1: Extract Image Metadata and Compute Hashes in Parallel
        // -------------------------------------------------------------
        long totalCount = imageFiles.Count;
        long processedCount = 0;
        using var throttle = new SemaphoreSlim(_maxDegreeOfParallelism, _maxDegreeOfParallelism);

        var hashLookup = new ConcurrentDictionary<Guid, ImageHashSignature>();

        var processingTasks = imageFiles.Select(async file =>
        {
            await throttle.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();

                // 1. Extract resolution without fully decoding pixel data if possible
                if (!file.ImageWidth.HasValue || !file.ImageHeight.HasValue)
                {
                    try
                    {
                        var info = new MagickImageInfo(file.FullPath);
                        file.ImageWidth = (int)info.Width;
                        file.ImageHeight = (int)info.Height;
                    }
                    catch
                    {
                        // Fallback will decode image below
                    }
                }

                // 2. Decode image, normalize EXIF orientation, and compute multi-orientation hashes
                using var image = new MagickImage(file.FullPath);
                image.AutoOrient();
                if (!file.ImageWidth.HasValue)
                {
                    file.ImageWidth = (int)image.Width;
                    file.ImageHeight = (int)image.Height;
                }

                // Downscale once to 64x64 grayscale so 0/90/180/270/flip variants are super fast
                using var small = (MagickImage)image.Clone();
                small.ColorSpace = ColorSpace.Gray;
                small.Resize(new MagickGeometry(64, 64) { IgnoreAspectRatio = true });

                ulong p0 = PerceptualHasher.ComputeHash(small);
                ulong d0 = DifferenceHasher.ComputeHash(small);

                using var rot90 = (MagickImage)small.Clone();
                rot90.Rotate(90);
                ulong p90 = PerceptualHasher.ComputeHash(rot90);
                ulong d90 = DifferenceHasher.ComputeHash(rot90);

                using var rot180 = (MagickImage)small.Clone();
                rot180.Rotate(180);
                ulong p180 = PerceptualHasher.ComputeHash(rot180);
                ulong d180 = DifferenceHasher.ComputeHash(rot180);

                using var rot270 = (MagickImage)small.Clone();
                rot270.Rotate(270);
                ulong p270 = PerceptualHasher.ComputeHash(rot270);
                ulong d270 = DifferenceHasher.ComputeHash(rot270);

                using var flipped = (MagickImage)small.Clone();
                flipped.Flop();
                ulong pFlip = PerceptualHasher.ComputeHash(flipped);
                ulong dFlip = DifferenceHasher.ComputeHash(flipped);

                hashLookup[file.Id] = new ImageHashSignature(
                    p0, d0,
                    [(p0, d0, 0), (p90, d90, 90), (p180, d180, 180), (p270, d270, 270), (pFlip, dFlip, -1)]);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MagickException)
            {
                // Inaccessible or corrupt image file; skip hashing
            }
            finally
            {
                throttle.Release();
                long current = Interlocked.Increment(ref processedCount);
                if (progress != null && (current % 5 == 0 || current == totalCount))
                {
                    double percent = (60.0 * current) / totalCount;
                    progress.Report(new ScanProgress(
                        CurrentFile: file.FullPath,
                        ProcessedFiles: current,
                        TotalFiles: totalCount,
                        CurrentPhase: "Computing image visual hashes",
                        PercentComplete: percent,
                        BytesProcessed: current,
                        TotalBytes: totalCount,
                        EstimatedTimeRemaining: EstimateRemaining(stopwatch.Elapsed, current, totalCount)));
                }
            }
        });

        await Task.WhenAll(processingTasks).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();

        // -------------------------------------------------------------
        // Step 2: Compare Hashes & Cluster Similar Images (Disjoint-Set)
        // -------------------------------------------------------------
        var validFiles = imageFiles.Where(f => hashLookup.ContainsKey(f.Id)).ToList();
        if (validFiles.Count < 2)
        {
            return [];
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: validFiles.Count,
            TotalFiles: totalCount,
            CurrentPhase: "Clustering similar images",
            PercentComplete: 65.0,
            BytesProcessed: validFiles.Count,
            TotalBytes: totalCount));

        var dsu = new DisjointSet(validFiles.Count);
        var similarityScores = new ConcurrentDictionary<(int, int), double>();

        for (int i = 0; i < validFiles.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var hashA = hashLookup[validFiles[i].Id];

            for (int j = i + 1; j < validFiles.Count; j++)
            {
                var hashB = hashLookup[validFiles[j].Id];

                // Evaluate best visual match across 0°, 90°, 180°, 270°, and horizontal flip
                double bestCombined = 0.0;
                int bestOrientation = 0;

                foreach (var variant in hashB.Variants)
                {
                    double pSim = PerceptualHasher.Similarity(hashA.PHash, variant.PHash);
                    double dSim = DifferenceHasher.Similarity(hashA.DHash, variant.DHash);
                    // Require both pHash and dHash to contribute to avoid single-hash false positives
                    double combined = (0.60 * pSim) + (0.40 * dSim);
                    if (combined > bestCombined)
                    {
                        bestCombined = combined;
                        bestOrientation = variant.Orientation;
                    }
                }

                if (bestCombined >= threshold)
                {
                    if (_useSsimVerification)
                    {
                        try
                        {
                            double ssim;
                            if (bestOrientation == 0)
                            {
                                ssim = SsimCalculator.CalculateSsim(validFiles[i].FullPath, validFiles[j].FullPath);
                            }
                            else
                            {
                                using var imgA = new MagickImage(validFiles[i].FullPath);
                                using var imgB = new MagickImage(validFiles[j].FullPath);
                                imgA.AutoOrient();
                                imgB.AutoOrient();
                                if (bestOrientation == -1) imgB.Flop();
                                else imgB.Rotate(bestOrientation);
                                ssim = SsimCalculator.CalculateSsim(imgA, imgB);
                            }

                            // Allow realistic tolerance for JPEG/WhatsApp recompression and resizing
                            double ssimFloor = Math.Clamp((threshold - 18.0) / 100.0, 0.55, 0.85);
                            if (ssim >= ssimFloor)
                            {
                                double finalScore = (0.5 * bestCombined) + (0.5 * ssim * 100.0);
                                dsu.Union(i, j);
                                similarityScores[(i, j)] = Math.Clamp(finalScore, 0.0, 100.0);
                            }
                        }
                        catch
                        {
                            dsu.Union(i, j);
                            similarityScores[(i, j)] = bestCombined;
                        }
                    }
                    else
                    {
                        dsu.Union(i, j);
                        similarityScores[(i, j)] = bestCombined;
                    }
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

            // Calculate average similarity among paired matches in this cluster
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

            // Representative: image with highest total resolution (width * height)
            var representative = clusterFiles
                .OrderByDescending(f => (f.ImageWidth ?? 0) * (f.ImageHeight ?? 0))
                .ThenByDescending(f => f.FileSize)
                .First();

            var comparisonMethod = _useSsimVerification ? ComparisonMethod.ImageSSIM : ComparisonMethod.ImagePerceptual;
            var group = new DuplicateGroup(clusterFiles, comparisonMethod, Math.Round(groupSimilarity, 2))
            {
                Representative = representative
            };

            duplicateGroups.Add(group);
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: totalCount,
            TotalFiles: totalCount,
            CurrentPhase: "Image comparison complete",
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

    private sealed record ImageHashSignature(
        ulong PHash,
        ulong DHash,
        (ulong PHash, ulong DHash, int Orientation)[] Variants);
}
