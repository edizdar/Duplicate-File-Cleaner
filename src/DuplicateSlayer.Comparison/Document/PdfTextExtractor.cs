using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

namespace DuplicateSlayer.Comparison.Document;

/// <summary>
/// Provides stream-based plain text extraction from PDF documents, including stream decompression and operator parsing.
/// </summary>
public static partial class PdfTextExtractor
{
    private static readonly byte[] StreamStartMarker = "stream"u8.ToArray();
    private static readonly byte[] StreamEndMarker = "endstream"u8.ToArray();

    /// <summary>
    /// Extracts readable plain text from a PDF file.
    /// </summary>
    /// <param name="filePath">The absolute path to the PDF document.</param>
    /// <returns>Extracted plain text or an empty string if extraction fails.</returns>
    public static string ExtractText(string filePath)
    {
        ArgumentException.ThrowIfNullOrEmpty(filePath);

        try
        {
            using var fileStream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            return ExtractText(fileStream);
        }
        catch
        {
            return string.Empty;
        }
    }

    /// <summary>
    /// Extracts readable plain text from a PDF stream asynchronously.
    /// </summary>
    /// <param name="stream">The PDF content stream.</param>
    /// <returns>Extracted plain text.</returns>
    public static string ExtractText(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);

        try
        {
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            byte[] fileBytes = ms.ToArray();

            var sb = new StringBuilder();

            // Locate and extract all stream blocks
            int index = 0;
            while (index < fileBytes.Length)
            {
                int streamStart = FindSequence(fileBytes, StreamStartMarker, index);
                if (streamStart == -1)
                {
                    break;
                }

                // Advance past "stream\r\n" or "stream\n"
                int dataStart = streamStart + StreamStartMarker.Length;
                if (dataStart < fileBytes.Length && fileBytes[dataStart] == '\r') dataStart++;
                if (dataStart < fileBytes.Length && fileBytes[dataStart] == '\n') dataStart++;

                int streamEnd = FindSequence(fileBytes, StreamEndMarker, dataStart);
                if (streamEnd == -1)
                {
                    break;
                }

                int dataLength = streamEnd - dataStart;
                if (dataLength > 0 && dataStart + dataLength <= fileBytes.Length)
                {
                    byte[] streamData = new byte[dataLength];
                    Buffer.BlockCopy(fileBytes, dataStart, streamData, 0, dataLength);

                    // Decompress if zlib compressed
                    byte[] decompressed = TryDecompress(streamData) ?? streamData;
                    string streamContent = Encoding.Latin1.GetString(decompressed);

                    ExtractTextFromPdfOperators(streamContent, sb);
                }

                index = streamEnd + StreamEndMarker.Length;
            }

            string result = sb.ToString().Trim();

            // If operator-based extraction yielded no text, fallback to extracting printable runs
            if (result.Length < 10)
            {
                result = ExtractPrintableStrings(fileBytes);
            }

            return result;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static void ExtractTextFromPdfOperators(string content, StringBuilder sb)
    {
        // 1. Match BT ... ET blocks
        int btPos = 0;
        while ((btPos = content.IndexOf("BT", btPos, StringComparison.Ordinal)) != -1)
        {
            int etPos = content.IndexOf("ET", btPos, StringComparison.Ordinal);
            if (etPos == -1)
            {
                etPos = content.Length;
            }

            string textBlock = content.Substring(btPos, etPos - btPos);

            // Match (string) Tj or ' or "
            var tjMatches = Regex.Matches(textBlock, @"\((?<text>(?:[^()\\]|\\.)*)\)\s*(?:Tj|'|"")");
            foreach (Match match in tjMatches)
            {
                string raw = match.Groups["text"].Value;
                sb.Append(UnescapePdfString(raw)).Append(' ');
            }

            // Match [ (text1) 20 (text2) ] TJ
            var tjArrayMatches = Regex.Matches(textBlock, @"\[(?<array>.*?)\]\s*TJ", RegexOptions.Singleline);
            foreach (Match match in tjArrayMatches)
            {
                string arrayContent = match.Groups["array"].Value;
                var innerMatches = Regex.Matches(arrayContent, @"\((?<text>(?:[^()\\]|\\.)*)\)");
                foreach (Match inner in innerMatches)
                {
                    string raw = inner.Groups["text"].Value;
                    sb.Append(UnescapePdfString(raw));
                }
                sb.Append(' ');
            }

            // Match hex strings <48656C6C6F> Tj
            var hexMatches = Regex.Matches(textBlock, @"\<(?<hex>[0-9A-Fa-f]+)\>\s*Tj");
            foreach (Match match in hexMatches)
            {
                string hex = match.Groups["hex"].Value;
                sb.Append(DecodeHex(hex)).Append(' ');
            }

            sb.AppendLine();
            btPos = etPos + 2;
        }
    }

    private static string UnescapePdfString(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        return input
            .Replace(@"\n", "\n")
            .Replace(@"\r", "\r")
            .Replace(@"\t", "\t")
            .Replace(@"\(", "(")
            .Replace(@"\)", ")")
            .Replace(@"\\", "\\");
    }

    private static string DecodeHex(string hex)
    {
        if (hex.Length % 2 != 0) hex += "0";
        var bytes = new byte[hex.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
        }
        return Encoding.UTF8.GetString(bytes);
    }

    private static byte[]? TryDecompress(byte[] input)
    {
        if (input.Length < 2) return null;

        // Try ZLibStream (.NET 7/8 native support)
        try
        {
            using var ms = new MemoryStream(input);
            using var zlib = new ZLibStream(ms, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            return output.ToArray();
        }
        catch
        {
            // Fallback to DeflateStream by skipping 2-byte zlib header
            try
            {
                using var ms = new MemoryStream(input, 2, input.Length - 2);
                using var deflate = new DeflateStream(ms, CompressionMode.Decompress);
                using var output = new MemoryStream();
                deflate.CopyTo(output);
                return output.ToArray();
            }
            catch
            {
                return null;
            }
        }
    }

    private static string ExtractPrintableStrings(byte[] bytes)
    {
        var sb = new StringBuilder();
        int runStart = -1;

        for (int i = 0; i < bytes.Length; i++)
        {
            byte b = bytes[i];
            bool isPrintable = (b >= 32 && b <= 126) || b == 9 || b == 10 || b == 13;

            if (isPrintable)
            {
                if (runStart == -1) runStart = i;
            }
            else
            {
                if (runStart != -1 && (i - runStart) >= 4)
                {
                    string candidate = Encoding.Latin1.GetString(bytes, runStart, i - runStart);
                    if (!candidate.StartsWith('%') && !candidate.StartsWith('/') && !candidate.Contains("endobj"))
                    {
                        sb.Append(candidate).Append(' ');
                    }
                }
                runStart = -1;
            }
        }

        return sb.ToString();
    }

    private static int FindSequence(byte[] buffer, byte[] pattern, int startIndex)
    {
        int max = buffer.Length - pattern.Length;
        for (int i = startIndex; i <= max; i++)
        {
            if (buffer[i] != pattern[0]) continue;

            bool match = true;
            for (int j = 1; j < pattern.Length; j++)
            {
                if (buffer[i + j] != pattern[j])
                {
                    match = false;
                    break;
                }
            }

            if (match) return i;
        }

        return -1;
    }
}
