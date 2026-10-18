using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.FileOps;

/// <summary>
/// Provides export capabilities generating detailed audit reports in CSV, HTML, and JSON formats.
/// </summary>
public interface IReportGenerator
{
    /// <summary>
    /// Generates a CSV report summarizing the duplicate scan result and detailed file listings.
    /// </summary>
    /// <param name="result">The scan outcome model.</param>
    /// <param name="outputPath">The target file path on disk.</param>
    void GenerateCsvReport(ScanResult result, string outputPath);

    /// <summary>
    /// Asynchronously generates a CSV report.
    /// </summary>
    /// <param name="result">The scan outcome model.</param>
    /// <param name="outputPath">The target file path on disk.</param>
    /// <param name="ct">Cancellation token.</param>
    Task GenerateCsvReportAsync(ScanResult result, string outputPath, CancellationToken ct = default);

    /// <summary>
    /// Generates an HTML report with a styled dark theme presenting scan metrics and duplicate clusters.
    /// </summary>
    /// <param name="result">The scan outcome model.</param>
    /// <param name="outputPath">The target file path on disk.</param>
    void GenerateHtmlReport(ScanResult result, string outputPath);

    /// <summary>
    /// Asynchronously generates an HTML report with dark theme styling.
    /// </summary>
    /// <param name="result">The scan outcome model.</param>
    /// <param name="outputPath">The target file path on disk.</param>
    /// <param name="ct">Cancellation token.</param>
    Task GenerateHtmlReportAsync(ScanResult result, string outputPath, CancellationToken ct = default);

    /// <summary>
    /// Generates a structured JSON report containing complete scan statistics and file records.
    /// </summary>
    /// <param name="result">The scan outcome model.</param>
    /// <param name="outputPath">The target file path on disk.</param>
    void GenerateJsonReport(ScanResult result, string outputPath);

    /// <summary>
    /// Asynchronously generates a structured JSON report.
    /// </summary>
    /// <param name="result">The scan outcome model.</param>
    /// <param name="outputPath">The target file path on disk.</param>
    /// <param name="ct">Cancellation token.</param>
    Task GenerateJsonReportAsync(ScanResult result, string outputPath, CancellationToken ct = default);
}
