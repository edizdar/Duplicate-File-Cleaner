using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.RegularExpressions;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Comparison.Document;

/// <summary>
/// Orchestrates semantic document comparison via plain-text extraction, word-level Jaccard similarity, and vector cosine similarity.
/// </summary>
public class DocumentCompareService : IFileComparer
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pdf", ".docx", ".xlsx", ".pptx", ".txt", ".md", ".rtf", ".csv", ".json", ".xml", ".html", ".htm"
    };

    private static readonly Regex WordTokenizer = new(@"\b[\w'-]{2,}\b", RegexOptions.Compiled);

    private readonly int _maxDegreeOfParallelism;

    /// <summary>
    /// Initializes a new instance of the <see cref="DocumentCompareService"/> class.
    /// </summary>
    /// <param name="maxDegreeOfParallelism">Optional concurrency limit for text extraction and analysis.</param>
    public DocumentCompareService(int? maxDegreeOfParallelism = null)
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

        var docFiles = files
            .Where(f => SupportedExtensions.Contains(f.Extension))
            .ToList();

        if (docFiles.Count < 2)
        {
            return [];
        }

        var stopwatch = Stopwatch.StartNew();
        long totalCount = docFiles.Count;
        long processedCount = 0;
        using var throttle = new SemaphoreSlim(_maxDegreeOfParallelism, _maxDegreeOfParallelism);

        // -------------------------------------------------------------
        // Step 1: Extract Text and Build Word Sets in Parallel
        // -------------------------------------------------------------
        var textLookup = new ConcurrentDictionary<Guid, string>();
        var wordFreqLookup = new ConcurrentDictionary<Guid, Dictionary<string, int>>();

        var extractionTasks = docFiles.Select(async file =>
        {
            await throttle.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                ct.ThrowIfCancellationRequested();

                string text = await ExtractDocumentTextAsync(file, ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    textLookup[file.Id] = text;

                    // Tokenize into term frequency map
                    var frequencies = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                    var matches = WordTokenizer.Matches(text);
                    foreach (Match m in matches)
                    {
                        string word = m.Value.ToLowerInvariant();
                        frequencies[word] = frequencies.GetValueOrDefault(word, 0) + 1;
                    }

                    if (frequencies.Count > 0)
                    {
                        wordFreqLookup[file.Id] = frequencies;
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
                    double percent = (60.0 * current) / totalCount;
                    progress.Report(new ScanProgress(
                        CurrentFile: file.FullPath,
                        ProcessedFiles: current,
                        TotalFiles: totalCount,
                        CurrentPhase: "Extracting document textual contents",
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
        // Step 2: Compare Word Sets with Jaccard & Cosine Similarities
        // -------------------------------------------------------------
        var validFiles = docFiles.Where(f => wordFreqLookup.ContainsKey(f.Id)).ToList();
        if (validFiles.Count < 2)
        {
            return [];
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: validFiles.Count,
            TotalFiles: totalCount,
            CurrentPhase: "Calculating document text similarities",
            PercentComplete: 65.0,
            BytesProcessed: validFiles.Count,
            TotalBytes: totalCount));

        var dsu = new DisjointSet(validFiles.Count);
        var similarityScores = new ConcurrentDictionary<(int, int), double>();
        const double Threshold = 85.0; // 85% text similarity

        for (int i = 0; i < validFiles.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            var freqA = wordFreqLookup[validFiles[i].Id];

            for (int j = i + 1; j < validFiles.Count; j++)
            {
                var freqB = wordFreqLookup[validFiles[j].Id];

                double jaccard = CalculateJaccardSimilarity(freqA.Keys, freqB.Keys);
                double cosine = CalculateCosineSimilarity(freqA, freqB);

                // Blend Jaccard (word overlap) and Cosine (word frequency distribution)
                double compositeScore = (jaccard * 0.5) + (cosine * 0.5);

                if (compositeScore >= Threshold)
                {
                    dsu.Union(i, j);
                    similarityScores[(i, j)] = compositeScore;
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

            double groupSimilarity = Threshold;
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

            // Representative: file with largest size or earliest creation date
            var representative = clusterFiles
                .OrderByDescending(f => f.FileSize)
                .ThenBy(f => f.CreatedDate)
                .First();

            var group = new DuplicateGroup(clusterFiles, ComparisonMethod.DocumentText, Math.Round(groupSimilarity, 2))
            {
                Representative = representative
            };

            duplicateGroups.Add(group);
        }

        progress?.Report(new ScanProgress(
            CurrentFile: string.Empty,
            ProcessedFiles: totalCount,
            TotalFiles: totalCount,
            CurrentPhase: "Document comparison complete",
            PercentComplete: 100.0,
            BytesProcessed: totalCount,
            TotalBytes: totalCount,
            EstimatedTimeRemaining: TimeSpan.Zero));

        return duplicateGroups;
    }

    /// <summary>
    /// Calculates word-level Jaccard similarity percentage between two sets of words (0.0 to 100.0).
    /// </summary>
    public static double CalculateJaccardSimilarity(IEnumerable<string> words1, IEnumerable<string> words2)
    {
        var set1 = words1 is ISet<string> s1 ? s1 : new HashSet<string>(words1, StringComparer.OrdinalIgnoreCase);
        var set2 = words2 is ISet<string> s2 ? s2 : new HashSet<string>(words2, StringComparer.OrdinalIgnoreCase);

        if (set1.Count == 0 && set2.Count == 0) return 100.0;
        if (set1.Count == 0 || set2.Count == 0) return 0.0;

        int intersectionCount = set1.Count(set2.Contains);
        int unionCount = set1.Count + set2.Count - intersectionCount;

        if (unionCount == 0) return 100.0;
        return (double)intersectionCount / unionCount * 100.0;
    }

    /// <summary>
    /// Computes the Cosine Similarity percentage between two term-frequency distributions (0.0 to 100.0).
    /// </summary>
    public static double CalculateCosineSimilarity(
        IReadOnlyDictionary<string, int> freq1,
        IReadOnlyDictionary<string, int> freq2)
    {
        ArgumentNullException.ThrowIfNull(freq1);
        ArgumentNullException.ThrowIfNull(freq2);

        if (freq1.Count == 0 && freq2.Count == 0) return 100.0;
        if (freq1.Count == 0 || freq2.Count == 0) return 0.0;

        double dotProduct = 0.0;
        double norm1 = 0.0;
        double norm2 = 0.0;

        foreach (var (word, count) in freq1)
        {
            norm1 += count * count;
            if (freq2.TryGetValue(word, out int count2))
            {
                dotProduct += count * count2;
            }
        }

        foreach (var (_, count) in freq2)
        {
            norm2 += count * count;
        }

        if (norm1 == 0.0 || norm2 == 0.0) return 0.0;

        double cosine = dotProduct / (Math.Sqrt(norm1) * Math.Sqrt(norm2));
        return Math.Clamp(cosine * 100.0, 0.0, 100.0);
    }

    private static async Task<string> ExtractDocumentTextAsync(ScannedFile file, CancellationToken ct)
    {
        string ext = file.Extension.ToLowerInvariant();

        return ext switch
        {
            ".pdf" => await Task.Run(() => PdfTextExtractor.ExtractText(file.FullPath), ct).ConfigureAwait(false),
            ".docx" or ".xlsx" or ".pptx" => await Task.Run(() => OfficeTextExtractor.ExtractText(file.FullPath), ct).ConfigureAwait(false),
            _ => await ReadPlainTextFileAsync(file.FullPath, ct).ConfigureAwait(false)
        };
    }

    private static async Task<string> ReadPlainTextFileAsync(string filePath, CancellationToken ct)
    {
        var options = new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan
        };

        using var stream = new FileStream(filePath, options);
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(ct).ConfigureAwait(false);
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
