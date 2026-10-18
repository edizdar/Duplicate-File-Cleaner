namespace DuplicateSlayer.Core.Helpers;

/// <summary>
/// Utility class for formatting byte sizes into human-readable strings.
/// </summary>
public static class ByteSizeFormatter
{
    private static readonly string[] SizeSuffixes = ["B", "KB", "MB", "GB", "TB", "PB", "EB"];

    /// <summary>
    /// Formats the specified number of bytes into a human-readable representation (e.g. "12.45 MB").
    /// </summary>
    /// <param name="bytes">The number of bytes to format.</param>
    /// <returns>A formatted string with appropriate unit suffix.</returns>
    public static string Format(long bytes)
    {
        if (bytes == 0)
        {
            return "0 B";
        }

        if (bytes < 0)
        {
            return $"-{Format(-bytes)}";
        }

        int place = Convert.ToInt32(Math.Floor(Math.Log(bytes, 1024)));
        if (place >= SizeSuffixes.Length)
        {
            place = SizeSuffixes.Length - 1;
        }

        double num = Math.Round(bytes / Math.Pow(1024, place), 2);
        return $"{num:F2} {SizeSuffixes[place]}";
    }
}
