namespace DuplicateSlayer.Comparison.Audio;

/// <summary>
/// Encapsulates extracted audio metadata used for similarity comparisons.
/// </summary>
/// <param name="Title">The song or track title.</param>
/// <param name="Artist">The lead artist or performing group.</param>
/// <param name="Album">The containing album name.</param>
/// <param name="Duration">Total audio playback duration.</param>
/// <param name="Bitrate">Audio bitrate in kbps.</param>
public sealed record AudioTagInfo(
    string Title,
    string Artist,
    string Album,
    TimeSpan Duration,
    int Bitrate);

/// <summary>
/// Provides audio tag extraction and fuzzy similarity scoring using weighted Levenshtein distance.
/// </summary>
public class TagCompareService
{
    /// <summary>
    /// Gets or sets the weight for title matching (default 0.40).
    /// </summary>
    public double TitleWeight { get; init; } = 0.40;

    /// <summary>
    /// Gets or sets the weight for artist matching (default 0.30).
    /// </summary>
    public double ArtistWeight { get; init; } = 0.30;

    /// <summary>
    /// Gets or sets the weight for album matching (default 0.20).
    /// </summary>
    public double AlbumWeight { get; init; } = 0.20;

    /// <summary>
    /// Gets or sets the weight for duration matching (default 0.10).
    /// </summary>
    public double DurationWeight { get; init; } = 0.10;

    /// <summary>
    /// Maximum duration difference in seconds before duration similarity drops to 0% (default 30.0s).
    /// </summary>
    public double MaxDurationToleranceSeconds { get; init; } = 30.0;

    /// <summary>
    /// Reads ID3, Vorbis, or FLAC tags from an audio file on disk using TagLibSharp.
    /// </summary>
    /// <param name="filePath">The absolute path to the audio file.</param>
    /// <returns>Extracted <see cref="AudioTagInfo"/> or null if file cannot be parsed.</returns>
    public static AudioTagInfo? ExtractTagInfo(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        try
        {
            using var tagFile = TagLib.File.Create(filePath);
            string title = tagFile.Tag.Title?.Trim() ?? string.Empty;
            string artist = (tagFile.Tag.FirstPerformer ?? tagFile.Tag.FirstAlbumArtist)?.Trim() ?? string.Empty;
            string album = tagFile.Tag.Album?.Trim() ?? string.Empty;
            TimeSpan duration = tagFile.Properties.Duration;
            int bitrate = tagFile.Properties.AudioBitrate;

            return new AudioTagInfo(title, artist, album, duration, bitrate);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Computes a composite fuzzy similarity score between two audio files (0.0 to 100.0).
    /// </summary>
    /// <param name="filePath1">The first audio file path.</param>
    /// <param name="filePath2">The second audio file path.</param>
    /// <returns>A similarity score between 0.0 and 100.0.</returns>
    public double CompareFiles(string filePath1, string filePath2)
    {
        var tag1 = ExtractTagInfo(filePath1);
        var tag2 = ExtractTagInfo(filePath2);

        if (tag1 == null || tag2 == null)
        {
            return 0.0;
        }

        return CompareTags(tag1, tag2);
    }

    /// <summary>
    /// Computes a composite fuzzy similarity score between two <see cref="AudioTagInfo"/> instances.
    /// </summary>
    /// <param name="tag1">The first audio metadata container.</param>
    /// <param name="tag2">The second audio metadata container.</param>
    /// <returns>A weighted similarity score from 0.0 to 100.0.</returns>
    public double CompareTags(AudioTagInfo tag1, AudioTagInfo tag2)
    {
        ArgumentNullException.ThrowIfNull(tag1);
        ArgumentNullException.ThrowIfNull(tag2);

        string normTitle1 = NormalizeString(tag1.Title);
        string normTitle2 = NormalizeString(tag2.Title);
        string normArtist1 = NormalizeString(tag1.Artist);
        string normArtist2 = NormalizeString(tag2.Artist);
        string normAlbum1 = NormalizeString(tag1.Album);
        string normAlbum2 = NormalizeString(tag2.Album);

        // Critical safety check: two untagged files MUST NOT match as 100% duplicates!
        bool hasTitle = !string.IsNullOrEmpty(normTitle1) && !string.IsNullOrEmpty(normTitle2);
        bool hasArtist = !string.IsNullOrEmpty(normArtist1) && !string.IsNullOrEmpty(normArtist2);
        if (!hasTitle && !hasArtist)
        {
            return 0.0;
        }

        double weightedSum = 0.0;
        double totalWeight = 0.0;

        if (!string.IsNullOrEmpty(normTitle1) || !string.IsNullOrEmpty(normTitle2))
        {
            weightedSum += StringSimilarity(normTitle1, normTitle2) * TitleWeight;
            totalWeight += TitleWeight;
        }

        if (!string.IsNullOrEmpty(normArtist1) || !string.IsNullOrEmpty(normArtist2))
        {
            weightedSum += StringSimilarity(normArtist1, normArtist2) * ArtistWeight;
            totalWeight += ArtistWeight;
        }

        if (!string.IsNullOrEmpty(normAlbum1) || !string.IsNullOrEmpty(normAlbum2))
        {
            weightedSum += StringSimilarity(normAlbum1, normAlbum2) * AlbumWeight;
            totalWeight += AlbumWeight;
        }

        double durationSim = CalculateDurationSimilarity(tag1.Duration, tag2.Duration, MaxDurationToleranceSeconds);
        weightedSum += durationSim * DurationWeight;
        totalWeight += DurationWeight;

        if (totalWeight <= 0)
        {
            return 0.0;
        }

        return Math.Clamp(weightedSum / totalWeight, 0.0, 100.0);
    }

    /// <summary>
    /// Calculates similarity between two durations based on absolute difference in seconds.
    /// </summary>
    public static double CalculateDurationSimilarity(TimeSpan d1, TimeSpan d2, double maxToleranceSeconds = 30.0)
    {
        double diff = Math.Abs((d1 - d2).TotalSeconds);
        if (diff <= 1.0)
        {
            return 100.0;
        }

        if (diff >= maxToleranceSeconds)
        {
            return 0.0;
        }

        return Math.Max(0.0, (1.0 - (diff / maxToleranceSeconds)) * 100.0);
    }

    /// <summary>
    /// Calculates normalized string similarity based on Levenshtein distance (0.0 to 100.0).
    /// </summary>
    /// <param name="s1">First string.</param>
    /// <param name="s2">Second string.</param>
    /// <returns>Percentage similarity.</returns>
    public static double StringSimilarity(string s1, string s2)
    {
        if (string.IsNullOrEmpty(s1) || string.IsNullOrEmpty(s2))
        {
            return 0.0;
        }

        if (string.Equals(s1, s2, StringComparison.OrdinalIgnoreCase))
        {
            return 100.0;
        }

        int distance = LevenshteinDistance(s1, s2);
        int maxLen = Math.Max(s1.Length, s2.Length);

        return Math.Max(0.0, (1.0 - ((double)distance / maxLen)) * 100.0);
    }

    /// <summary>
    /// Computes the Levenshtein edit distance between two strings using an optimized two-row DP approach.
    /// </summary>
    /// <param name="s">Source string.</param>
    /// <param name="t">Target string.</param>
    /// <returns>The minimal count of single-character edits (insertions, deletions, substitutions).</returns>
    public static int LevenshteinDistance(string s, string t)
    {
        ArgumentNullException.ThrowIfNull(s);
        ArgumentNullException.ThrowIfNull(t);

        if (s.Length == 0) return t.Length;
        if (t.Length == 0) return s.Length;

        // Ensure s is the shorter string to minimize array allocation
        if (s.Length > t.Length)
        {
            (s, t) = (t, s);
        }

        int sLen = s.Length;
        int tLen = t.Length;

        int[] previousRow = new int[sLen + 1];
        int[] currentRow = new int[sLen + 1];

        for (int i = 0; i <= sLen; i++)
        {
            previousRow[i] = i;
        }

        for (int j = 1; j <= tLen; j++)
        {
            currentRow[0] = j;
            char tChar = char.ToLowerInvariant(t[j - 1]);

            for (int i = 1; i <= sLen; i++)
            {
                char sChar = char.ToLowerInvariant(s[i - 1]);
                int cost = (sChar == tChar) ? 0 : 1;

                int insertion = currentRow[i - 1] + 1;
                int deletion = previousRow[i] + 1;
                int substitution = previousRow[i - 1] + cost;

                currentRow[i] = Math.Min(Math.Min(insertion, deletion), substitution);
            }

            Array.Copy(currentRow, previousRow, sLen + 1);
        }

        return previousRow[sLen];
    }

    private static string NormalizeString(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        // Clean common boilerplate text in audio titles like "(Official Video)", "[Remastered]"
        string text = input.Trim();
        int parenIdx = text.IndexOfAny(['(', '[']);
        if (parenIdx > 0)
        {
            string suffix = text[parenIdx..].ToLowerInvariant();
            if (suffix.Contains("official") || suffix.Contains("remaster") || suffix.Contains("bonus") || suffix.Contains("edit") || suffix.Contains("audio"))
            {
                text = text[..parenIdx].Trim();
            }
        }

        return text;
    }
}
