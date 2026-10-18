using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using DuplicateSlayer.Core.Helpers;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.FileOps;

/// <summary>
/// Implements <see cref="IReportGenerator"/> to export scan outcomes and duplicate groups into CSV, HTML, and JSON formats.
/// </summary>
public sealed class ReportGenerator : IReportGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <inheritdoc/>
    public void GenerateCsvReport(ScanResult result, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        EnsureDirectoryExists(outputPath);

        var sb = new StringBuilder();
        sb.AppendLine("GroupId,ComparisonMethod,SimilarityScore,Status,IsSelected,FileName,FileSize,FormattedSize,FullPath,CreatedDate,ModifiedDate,Hash,Resolution,AudioBitrate");

        foreach (var group in result.Groups)
        {
            string groupId = group.Id.ToString();
            string method = group.ComparisonMethod.ToString();
            string score = group.SimilarityScore.ToString("F1");

            foreach (var file in group.Files)
            {
                bool isRep = ReferenceEquals(file, group.Representative) || file.Id == group.Representative?.Id;
                string status = isRep ? "Preserved (Keep)" : (file.IsSelected ? "Marked For Action" : "Duplicate");
                string resolution = file.Resolution ?? string.Empty;
                string bitrate = file.AudioBitrate.HasValue ? $"{file.AudioBitrate.Value} kbps" : string.Empty;

                sb.Append(EscapeCsv(groupId)).Append(',')
                  .Append(EscapeCsv(method)).Append(',')
                  .Append(EscapeCsv(score)).Append(',')
                  .Append(EscapeCsv(status)).Append(',')
                  .Append(file.IsSelected ? "true" : "false").Append(',')
                  .Append(EscapeCsv(file.FileName)).Append(',')
                  .Append(file.FileSize).Append(',')
                  .Append(EscapeCsv(file.FormattedFileSize)).Append(',')
                  .Append(EscapeCsv(file.FullPath)).Append(',')
                  .Append(EscapeCsv(file.CreatedDate.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
                  .Append(EscapeCsv(file.ModifiedDate.ToString("yyyy-MM-dd HH:mm:ss"))).Append(',')
                  .Append(EscapeCsv(file.Hash ?? file.PartialHash ?? string.Empty)).Append(',')
                  .Append(EscapeCsv(resolution)).Append(',')
                  .AppendLine(EscapeCsv(bitrate));
            }
        }

        File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
    }

    /// <inheritdoc/>
    public Task GenerateCsvReportAsync(ScanResult result, string outputPath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            GenerateCsvReport(result, outputPath);
        }, ct);
    }

    /// <inheritdoc/>
    public void GenerateJsonReport(ScanResult result, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        EnsureDirectoryExists(outputPath);

        var exportData = new
        {
            Summary = new
            {
                result.Id,
                result.StartTime,
                result.EndTime,
                ElapsedTime = result.FormattedElapsedTime,
                result.TotalFilesScanned,
                result.TotalDuplicatesFound,
                TotalDuplicateBytes = result.TotalDuplicateSize,
                FormattedTotalDuplicateSize = result.FormattedTotalDuplicateSize,
                TotalSpaceSaveableBytes = result.TotalSpaceSaveable,
                FormattedTotalSpaceSaveable = result.FormattedTotalSpaceSaveable,
                Status = result.State.ToString(),
                result.ErrorMessage,
                TotalGroups = result.Groups.Count
            },
            Groups = result.Groups.Select(g => new
            {
                g.Id,
                ComparisonMethod = g.ComparisonMethod.ToString(),
                g.SimilarityScore,
                g.FileCount,
                GroupSizeBytes = g.GroupSize,
                FormattedGroupSize = g.FormattedGroupSize,
                SpaceSaveableBytes = g.SpaceSaveable,
                FormattedSpaceSaveable = g.FormattedSpaceSaveable,
                RepresentativeFile = g.Representative?.FullPath,
                Files = g.Files.Select(f => new
                {
                    f.Id,
                    f.FileName,
                    f.FullPath,
                    f.Extension,
                    f.DirectoryPath,
                    SizeBytes = f.FileSize,
                    FormattedSize = f.FormattedFileSize,
                    f.CreatedDate,
                    f.ModifiedDate,
                    f.Hash,
                    f.PartialHash,
                    f.IsSelected,
                    IsRepresentative = ReferenceEquals(f, g.Representative) || f.Id == g.Representative?.Id,
                    f.Resolution,
                    f.AudioBitrate
                })
            })
        };

        string json = JsonSerializer.Serialize(exportData, JsonOptions);
        File.WriteAllText(outputPath, json, Encoding.UTF8);
    }

    /// <inheritdoc/>
    public Task GenerateJsonReportAsync(ScanResult result, string outputPath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            GenerateJsonReport(result, outputPath);
        }, ct);
    }

    /// <inheritdoc/>
    public void GenerateHtmlReport(ScanResult result, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        EnsureDirectoryExists(outputPath);

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("    <meta charset=\"UTF-8\">");
        sb.AppendLine("    <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        sb.AppendLine("    <title>DuplicateSlayer - Scan Report</title>");
        sb.AppendLine("    <style>");
        sb.AppendLine("        :root {");
        sb.AppendLine("            --bg-main: #0b0f19;");
        sb.AppendLine("            --bg-card: #151d2f;");
        sb.AppendLine("            --bg-card-alt: #1c273e;");
        sb.AppendLine("            --text-main: #f1f5f9;");
        sb.AppendLine("            --text-muted: #94a3b8;");
        sb.AppendLine("            --border: #2d3b55;");
        sb.AppendLine("            --accent: #38bdf8;");
        sb.AppendLine("            --accent-glow: rgba(56, 189, 248, 0.15);");
        sb.AppendLine("            --success: #34d399;");
        sb.AppendLine("            --success-bg: rgba(52, 211, 153, 0.15);");
        sb.AppendLine("            --danger: #f87171;");
        sb.AppendLine("            --danger-bg: rgba(248, 113, 113, 0.15);");
        sb.AppendLine("            --warning: #fbbf24;");
        sb.AppendLine("        }");
        sb.AppendLine("        * { box-sizing: border-box; margin: 0; padding: 0; }");
        sb.AppendLine("        body { font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Oxygen, Ubuntu, Cantarell, sans-serif; background: var(--bg-main); color: var(--text-main); line-height: 1.5; padding: 32px 16px; }");
        sb.AppendLine("        .container { max-width: 1300px; margin: 0 auto; }");
        sb.AppendLine("        .header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 28px; padding-bottom: 20px; border-bottom: 1px solid var(--border); }");
        sb.AppendLine("        .brand { font-size: 26px; font-weight: 700; color: var(--accent); letter-spacing: -0.5px; }");
        sb.AppendLine("        .timestamp { color: var(--text-muted); font-size: 14px; }");
        sb.AppendLine("        .grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(220px, 1fr)); gap: 18px; margin-bottom: 32px; }");
        sb.AppendLine("        .card { background: var(--bg-card); border: 1px solid var(--border); border-radius: 12px; padding: 20px; }");
        sb.AppendLine("        .card-label { font-size: 13px; font-weight: 500; color: var(--text-muted); text-transform: uppercase; letter-spacing: 0.5px; margin-bottom: 6px; }");
        sb.AppendLine("        .card-value { font-size: 28px; font-weight: 700; color: var(--text-main); }");
        sb.AppendLine("        .card-value.highlight { color: var(--success); }");
        sb.AppendLine("        .section-title { font-size: 20px; font-weight: 600; margin-bottom: 18px; display: flex; align-items: center; gap: 8px; }");
        sb.AppendLine("        .group-card { background: var(--bg-card); border: 1px solid var(--border); border-radius: 12px; margin-bottom: 24px; overflow: hidden; }");
        sb.AppendLine("        .group-header { background: var(--bg-card-alt); padding: 14px 20px; display: flex; justify-content: space-between; align-items: center; border-bottom: 1px solid var(--border); }");
        sb.AppendLine("        .group-title { font-size: 15px; font-weight: 600; color: var(--text-main); }");
        sb.AppendLine("        .badges { display: flex; gap: 8px; align-items: center; }");
        sb.AppendLine("        .badge { font-size: 12px; padding: 4px 10px; border-radius: 9999px; font-weight: 500; }");
        sb.AppendLine("        .badge-saveable { background: var(--success-bg); color: var(--success); border: 1px solid rgba(52, 211, 153, 0.3); }");
        sb.AppendLine("        .badge-method { background: var(--accent-glow); color: var(--accent); border: 1px solid rgba(56, 189, 248, 0.3); }");
        sb.AppendLine("        table { width: 100%; border-collapse: collapse; font-size: 13px; text-align: left; }");
        sb.AppendLine("        th { background: rgba(0, 0, 0, 0.2); color: var(--text-muted); font-weight: 600; padding: 12px 16px; border-bottom: 1px solid var(--border); }");
        sb.AppendLine("        td { padding: 12px 16px; border-bottom: 1px solid rgba(255, 255, 255, 0.05); }");
        sb.AppendLine("        tr:last-child td { border-bottom: none; }");
        sb.AppendLine("        tr:hover { background: rgba(255, 255, 255, 0.02); }");
        sb.AppendLine("        .status-keep { display: inline-flex; align-items: center; gap: 6px; color: var(--success); font-weight: 600; }");
        sb.AppendLine("        .status-duplicate { display: inline-flex; align-items: center; gap: 6px; color: var(--danger); font-weight: 500; }");
        sb.AppendLine("        .file-path { word-break: break-all; color: var(--text-muted); font-family: ui-monospace, monospace; font-size: 12px; }");
        sb.AppendLine("        .file-name { font-weight: 600; color: var(--text-main); display: block; margin-bottom: 2px; }");
        sb.AppendLine("        .hash-code { font-family: ui-monospace, monospace; font-size: 11px; color: var(--text-muted); }");
        sb.AppendLine("    </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("    <div class=\"container\">");
        sb.AppendLine("        <div class=\"header\">");
        sb.AppendLine("            <div class=\"brand\">⚡ DuplicateSlayer Report</div>");
        sb.AppendLine($"            <div class=\"timestamp\">Generated on {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC</div>");
        sb.AppendLine("        </div>");

        // Summary Cards
        sb.AppendLine("        <div class=\"grid\">");
        sb.AppendLine("            <div class=\"card\">");
        sb.AppendLine("                <div class=\"card-label\">Files Scanned</div>");
        sb.AppendLine($"                <div class=\"card-value\">{result.TotalFilesScanned:N0}</div>");
        sb.AppendLine("            </div>");
        sb.AppendLine("            <div class=\"card\">");
        sb.AppendLine("                <div class=\"card-label\">Duplicates Found</div>");
        sb.AppendLine($"                <div class=\"card-value\">{result.TotalDuplicatesFound:N0}</div>");
        sb.AppendLine("            </div>");
        sb.AppendLine("            <div class=\"card\">");
        sb.AppendLine("                <div class=\"card-label\">Reclaimable Space</div>");
        sb.AppendLine($"                <div class=\"card-value highlight\">{WebUtility.HtmlEncode(result.FormattedTotalSpaceSaveable)}</div>");
        sb.AppendLine("            </div>");
        sb.AppendLine("            <div class=\"card\">");
        sb.AppendLine("                <div class=\"card-label\">Scan Duration</div>");
        sb.AppendLine($"                <div class=\"card-value\">{WebUtility.HtmlEncode(result.FormattedElapsedTime)}</div>");
        sb.AppendLine("            </div>");
        sb.AppendLine("        </div>");

        // Duplicate Groups Breakdown
        sb.AppendLine($"        <div class=\"section-title\">Duplicate Clusters ({result.Groups.Count} Groups)</div>");

        int groupIndex = 1;
        foreach (var group in result.Groups)
        {
            sb.AppendLine("        <div class=\"group-card\">");
            sb.AppendLine("            <div class=\"group-header\">");
            sb.AppendLine($"                <div class=\"group-title\">Group #{groupIndex++} &bull; {group.FileCount} Files &bull; Total: {WebUtility.HtmlEncode(group.FormattedGroupSize)}</div>");
            sb.AppendLine("                <div class=\"badges\">");
            sb.AppendLine($"                    <span class=\"badge badge-saveable\">Saveable: {WebUtility.HtmlEncode(group.FormattedSpaceSaveable)}</span>");
            sb.AppendLine($"                    <span class=\"badge badge-method\">{group.ComparisonMethod} ({group.SimilarityScore:F1}%)</span>");
            sb.AppendLine("                </div>");
            sb.AppendLine("            </div>");
            sb.AppendLine("            <table>");
            sb.AppendLine("                <thead>");
            sb.AppendLine("                    <tr>");
            sb.AppendLine("                        <th style=\"width: 15%;\">Action / Status</th>");
            sb.AppendLine("                        <th style=\"width: 45%;\">File Name &amp; Path</th>");
            sb.AppendLine("                        <th style=\"width: 12%;\">Size</th>");
            sb.AppendLine("                        <th style=\"width: 18%;\">Modified Date</th>");
            sb.AppendLine("                        <th style=\"width: 10%;\">Hash</th>");
            sb.AppendLine("                    </tr>");
            sb.AppendLine("                </thead>");
            sb.AppendLine("                <tbody>");

            foreach (var file in group.Files)
            {
                bool isRep = ReferenceEquals(file, group.Representative) || file.Id == group.Representative?.Id;
                string statusHtml = isRep
                    ? "<span class=\"status-keep\">✓ Preserve (Keep)</span>"
                    : (file.IsSelected ? "<span class=\"status-duplicate\">✗ Marked For Action</span>" : "<span class=\"status-duplicate\">● Duplicate</span>");

                string hashDisplay = !string.IsNullOrEmpty(file.Hash)
                    ? (file.Hash.Length > 12 ? $"{file.Hash[..12]}..." : file.Hash)
                    : (file.PartialHash ?? "-");

                sb.AppendLine("                    <tr>");
                sb.AppendLine($"                        <td>{statusHtml}</td>");
                sb.AppendLine("                        <td>");
                sb.AppendLine($"                            <span class=\"file-name\">{WebUtility.HtmlEncode(file.FileName)}</span>");
                sb.AppendLine($"                            <span class=\"file-path\">{WebUtility.HtmlEncode(file.FullPath)}</span>");
                sb.AppendLine("                        </td>");
                sb.AppendLine($"                        <td>{WebUtility.HtmlEncode(file.FormattedFileSize)}</td>");
                sb.AppendLine($"                        <td>{file.ModifiedDate:yyyy-MM-dd HH:mm:ss}</td>");
                sb.AppendLine($"                        <td><span class=\"hash-code\" title=\"{WebUtility.HtmlEncode(file.Hash ?? file.PartialHash ?? string.Empty)}\">{WebUtility.HtmlEncode(hashDisplay)}</span></td>");
                sb.AppendLine("                    </tr>");
            }

            sb.AppendLine("                </tbody>");
            sb.AppendLine("            </table>");
            sb.AppendLine("        </div>");
        }

        sb.AppendLine("    </div>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        File.WriteAllText(outputPath, sb.ToString(), Encoding.UTF8);
    }

    /// <inheritdoc/>
    public Task GenerateHtmlReportAsync(ScanResult result, string outputPath, CancellationToken ct = default)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();
            GenerateHtmlReport(result, outputPath);
        }, ct);
    }

    private static string EscapeCsv(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "\"\"";
        }

        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    private static void EnsureDirectoryExists(string filePath)
    {
        string? dir = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }
}
