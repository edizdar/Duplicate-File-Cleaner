using CommunityToolkit.Mvvm.ComponentModel;
using DuplicateSlayer.Core.Enums;

namespace DuplicateSlayer.Core.Models;

/// <summary>
/// Represents the pairwise comparison outcome between two scanned files.
/// </summary>
public partial class ComparisonResult : ObservableObject
{
    /// <summary>
    /// Backing field for <see cref="File1"/>.
    /// </summary>
    [ObservableProperty]
    private ScannedFile _file1 = null!;

    /// <summary>
    /// Backing field for <see cref="File2"/>.
    /// </summary>
    [ObservableProperty]
    private ScannedFile _file2 = null!;

    /// <summary>
    /// Backing field for <see cref="Method"/>.
    /// </summary>
    [ObservableProperty]
    private ComparisonMethod _method;

    /// <summary>
    /// Backing field for <see cref="SimilarityScore"/>. Scaled from 0.0 to 100.0.
    /// </summary>
    [ObservableProperty]
    private double _similarityScore;

    /// <summary>
    /// Backing field for <see cref="IsMatch"/>. Indicates whether the similarity meets the configured threshold.
    /// </summary>
    [ObservableProperty]
    private bool _isMatch;

    /// <summary>
    /// Backing field for <see cref="Details"/>.
    /// </summary>
    [ObservableProperty]
    private string? _details;

    /// <summary>
    /// Initializes a new instance of the <see cref="ComparisonResult"/> class.
    /// </summary>
    public ComparisonResult()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ComparisonResult"/> class with comparison metrics.
    /// </summary>
    /// <param name="file1">The first scanned file.</param>
    /// <param name="file2">The second scanned file.</param>
    /// <param name="method">The comparison method employed.</param>
    /// <param name="similarityScore">The similarity score between 0.0 and 100.0.</param>
    /// <param name="isMatch">True if considered duplicate/match.</param>
    /// <param name="details">Optional descriptive diagnostic information.</param>
    public ComparisonResult(
        ScannedFile file1,
        ScannedFile file2,
        ComparisonMethod method,
        double similarityScore,
        bool isMatch,
        string? details = null)
    {
        _file1 = file1;
        _file2 = file2;
        _method = method;
        _similarityScore = similarityScore;
        _isMatch = isMatch;
        _details = details;
    }
}
