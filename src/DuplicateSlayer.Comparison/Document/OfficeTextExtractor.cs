using System.IO.Compression;
using System.Text;
using System.Xml.Linq;

namespace DuplicateSlayer.Comparison.Document;

/// <summary>
/// Extracts plain text from Microsoft Office OpenXML documents (.docx, .xlsx, .pptx) using ZipArchive and XML parsing.
/// </summary>
public static class OfficeTextExtractor
{
    private static readonly XNamespace WordNs = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
    private static readonly XNamespace ExcelNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private static readonly XNamespace DrawingNs = "http://schemas.openxmlformats.org/drawingml/2006/main";

    /// <summary>
    /// Extracts plain text from an Office document (.docx, .xlsx, .pptx) or plain text format.
    /// </summary>
    /// <param name="filePath">The absolute path to the Office file.</param>
    /// <returns>Extracted plain text or an empty string if reading fails.</returns>
    public static string ExtractText(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        try
        {
            string ext = Path.GetExtension(filePath).ToLowerInvariant();

            return ext switch
            {
                ".docx" => ExtractFromDocx(filePath),
                ".xlsx" => ExtractFromXlsx(filePath),
                ".pptx" => ExtractFromPptx(filePath),
                _ => string.Empty
            };
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Extracts paragraph and run text from a Microsoft Word .docx archive.
    /// </summary>
    public static string ExtractFromDocx(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);

        var docEntry = zip.GetEntry("word/document.xml");
        if (docEntry == null)
        {
            return string.Empty;
        }

        using var entryStream = docEntry.Open();
        var xDoc = XDocument.Load(entryStream);
        var sb = new StringBuilder();

        // Iterate over paragraphs (<w:p>) to preserve layout
        var paragraphs = xDoc.Descendants(WordNs + "p");
        foreach (var paragraph in paragraphs)
        {
            var textRuns = paragraph.Descendants(WordNs + "t").Select(t => t.Value);
            string paragraphText = string.Concat(textRuns);
            if (!string.IsNullOrWhiteSpace(paragraphText))
            {
                sb.AppendLine(paragraphText.Trim());
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Extracts shared strings from a Microsoft Excel .xlsx workbook.
    /// </summary>
    public static string ExtractFromXlsx(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);

        var sharedEntry = zip.GetEntry("xl/sharedStrings.xml");
        if (sharedEntry == null)
        {
            return string.Empty;
        }

        using var entryStream = sharedEntry.Open();
        var xDoc = XDocument.Load(entryStream);
        var sb = new StringBuilder();

        var textElements = xDoc.Descendants(ExcelNs + "t");
        foreach (var t in textElements)
        {
            if (!string.IsNullOrWhiteSpace(t.Value))
            {
                sb.Append(t.Value).Append(' ');
            }
        }

        return sb.ToString();
    }

    /// <summary>
    /// Extracts slide text runs from a Microsoft PowerPoint .pptx presentation.
    /// </summary>
    public static string ExtractFromPptx(string filePath)
    {
        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);

        var sb = new StringBuilder();
        var slideEntries = zip.Entries.Where(e => e.FullName.StartsWith("ppt/slides/slide") && e.FullName.EndsWith(".xml"));

        foreach (var entry in slideEntries)
        {
            using var entryStream = entry.Open();
            var xDoc = XDocument.Load(entryStream);
            var textElements = xDoc.Descendants(DrawingNs + "t");
            foreach (var t in textElements)
            {
                if (!string.IsNullOrWhiteSpace(t.Value))
                {
                    sb.Append(t.Value).Append(' ');
                }
            }
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
