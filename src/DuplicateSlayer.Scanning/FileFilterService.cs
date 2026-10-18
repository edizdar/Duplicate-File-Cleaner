using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Scanning;

/// <summary>
/// Provides static validation and filtering methods to determine whether files and directories
/// conform to criteria defined in a <see cref="ScanProfile"/>.
/// </summary>
public static class FileFilterService
{
    private static readonly ConcurrentDictionary<string, Regex> RegexCache = new(StringComparer.Ordinal);
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Evaluates whether a file satisfies all criteria, constraints, and exclusions of the given profile.
    /// </summary>
    /// <param name="file">The file info to inspect.</param>
    /// <param name="profile">The active scan profile.</param>
    /// <param name="regexPattern">An optional regex pattern to match against the file name.</param>
    /// <returns><c>true</c> if the file should be included in the scan; otherwise, <c>false</c>.</returns>
    public static bool ShouldInclude(FileInfo file, ScanProfile profile, string? regexPattern = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(profile);

        try
        {
            // Verify file exists
            if (!file.Exists)
            {
                return false;
            }

            // Exclude path check
            if (IsPathExcluded(file.FullName, profile.ExcludePaths))
            {
                return false;
            }

            // Attributes check: Hidden files
            if (!profile.IncludeHiddenFiles && IsHiddenFile(file))
            {
                return false;
            }

            // Attributes check: System files
            if (!profile.IncludeSystemFiles && IsSystemFile(file))
            {
                return false;
            }

            // Extension filters (include and exclude)
            if (!MatchesExtensionFilter(file.Extension, profile.IncludeExtensions, profile.ExcludeExtensions))
            {
                return false;
            }

            // Size filters (min and max)
            if (!MatchesSizeFilter(file.Length, profile.MinFileSize, profile.MaxFileSize))
            {
                return false;
            }

            // Date filters (min and max)
            if (!MatchesDateFilter(file.LastWriteTimeUtc, profile.MinDate, profile.MaxDate))
            {
                return false;
            }

            // Optional regex pattern matching on file name
            if (!string.IsNullOrWhiteSpace(regexPattern) && !MatchesRegex(file.Name, regexPattern))
            {
                return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            return false;
        }
    }

    /// <summary>
    /// Evaluates whether a file path satisfies all criteria, constraints, and exclusions of the given profile.
    /// </summary>
    /// <param name="filePath">The absolute path to the file.</param>
    /// <param name="profile">The active scan profile.</param>
    /// <param name="regexPattern">An optional regex pattern to match against the file name.</param>
    /// <returns><c>true</c> if the file should be included in the scan; otherwise, <c>false</c>.</returns>
    public static bool ShouldInclude(string filePath, ScanProfile profile, string? regexPattern = null)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return false;
        }

        try
        {
            var fileInfo = new FileInfo(filePath);
            return ShouldInclude(fileInfo, profile, regexPattern);
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Determines whether a file extension satisfies the inclusion and exclusion lists.
    /// </summary>
    /// <param name="extension">The file extension, with or without leading period.</param>
    /// <param name="includeExtensions">The list of permitted extensions. If empty, all extensions are permitted.</param>
    /// <param name="excludeExtensions">The list of disallowed extensions.</param>
    /// <returns><c>true</c> if the extension is allowed; otherwise, <c>false</c>.</returns>
    public static bool MatchesExtensionFilter(
        string extension,
        IEnumerable<string>? includeExtensions,
        IEnumerable<string>? excludeExtensions)
    {
        string normalized = NormalizeExtension(extension);

        // Check exclusions first
        if (excludeExtensions != null)
        {
            foreach (var excluded in excludeExtensions)
            {
                if (string.IsNullOrWhiteSpace(excluded)) continue;
                if (string.Equals(normalized, NormalizeExtension(excluded), StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
        }

        // Check inclusions
        if (includeExtensions != null)
        {
            var includeList = includeExtensions.Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
            if (includeList.Count > 0)
            {
                return includeList.Any(inc => string.Equals(normalized, NormalizeExtension(inc), StringComparison.OrdinalIgnoreCase));
            }
        }

        return true;
    }

    /// <summary>
    /// Determines whether a file matches the extension criteria in the specified profile.
    /// </summary>
    /// <param name="file">The file info to inspect.</param>
    /// <param name="profile">The active scan profile.</param>
    /// <returns><c>true</c> if the file extension is allowed; otherwise, <c>false</c>.</returns>
    public static bool MatchesExtensionFilter(FileInfo file, ScanProfile profile)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(profile);
        return MatchesExtensionFilter(file.Extension, profile.IncludeExtensions, profile.ExcludeExtensions);
    }

    /// <summary>
    /// Determines whether a file size in bytes falls within the optional minimum and maximum bounds.
    /// </summary>
    /// <param name="fileSize">The file size in bytes.</param>
    /// <param name="minSize">Optional minimum size in bytes (inclusive).</param>
    /// <param name="maxSize">Optional maximum size in bytes (inclusive).</param>
    /// <returns><c>true</c> if within bounds; otherwise, <c>false</c>.</returns>
    public static bool MatchesSizeFilter(long fileSize, long? minSize, long? maxSize)
    {
        if (minSize.HasValue && fileSize < minSize.Value)
        {
            return false;
        }

        if (maxSize.HasValue && fileSize > maxSize.Value)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Determines whether a file matches the size range criteria in the specified profile.
    /// </summary>
    /// <param name="file">The file info to inspect.</param>
    /// <param name="profile">The active scan profile.</param>
    /// <returns><c>true</c> if the file size is within limits; otherwise, <c>false</c>.</returns>
    public static bool MatchesSizeFilter(FileInfo file, ScanProfile profile)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(profile);
        return MatchesSizeFilter(file.Length, profile.MinFileSize, profile.MaxFileSize);
    }

    /// <summary>
    /// Determines whether a timestamp falls within the optional minimum and maximum dates.
    /// </summary>
    /// <param name="fileDate">The file timestamp to evaluate.</param>
    /// <param name="minDate">Optional minimum date threshold (inclusive).</param>
    /// <param name="maxDate">Optional maximum date threshold (inclusive).</param>
    /// <returns><c>true</c> if within the date window; otherwise, <c>false</c>.</returns>
    public static bool MatchesDateFilter(DateTime fileDate, DateTime? minDate, DateTime? maxDate)
    {
        if (minDate.HasValue && fileDate < minDate.Value)
        {
            return false;
        }

        if (maxDate.HasValue && fileDate > maxDate.Value)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Determines whether a file matches the date range criteria in the specified profile.
    /// </summary>
    /// <param name="file">The file info to inspect.</param>
    /// <param name="profile">The active scan profile.</param>
    /// <returns><c>true</c> if the file timestamp is within limits; otherwise, <c>false</c>.</returns>
    public static bool MatchesDateFilter(FileInfo file, ScanProfile profile)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(profile);
        return MatchesDateFilter(file.LastWriteTimeUtc, profile.MinDate, profile.MaxDate);
    }

    /// <summary>
    /// Checks whether the file has the Hidden attribute or is prefixed with a dot.
    /// </summary>
    /// <param name="file">The file info to inspect.</param>
    /// <returns><c>true</c> if hidden; otherwise, <c>false</c>.</returns>
    public static bool IsHiddenFile(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            if (file.Attributes.HasFlag(FileAttributes.Hidden))
            {
                return true;
            }

            return file.Name.StartsWith('.') && file.Name.Length > 1;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Checks whether the given file attributes include the Hidden flag.
    /// </summary>
    /// <param name="attributes">The file attributes flags.</param>
    /// <returns><c>true</c> if hidden; otherwise, <c>false</c>.</returns>
    public static bool IsHiddenFile(FileAttributes attributes) => attributes.HasFlag(FileAttributes.Hidden);

    /// <summary>
    /// Checks whether the file has the System attribute.
    /// </summary>
    /// <param name="file">The file info to inspect.</param>
    /// <returns><c>true</c> if a system file; otherwise, <c>false</c>.</returns>
    public static bool IsSystemFile(FileInfo file)
    {
        ArgumentNullException.ThrowIfNull(file);
        try
        {
            return file.Attributes.HasFlag(FileAttributes.System);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Checks whether the given file attributes include the System flag.
    /// </summary>
    /// <param name="attributes">The file attributes flags.</param>
    /// <returns><c>true</c> if a system file; otherwise, <c>false</c>.</returns>
    public static bool IsSystemFile(FileAttributes attributes) => attributes.HasFlag(FileAttributes.System);

    /// <summary>
    /// Evaluates whether a filename matches a regular expression pattern.
    /// </summary>
    /// <param name="fileName">The filename to test.</param>
    /// <param name="pattern">The regular expression pattern.</param>
    /// <returns><c>true</c> if the name matches the pattern or if the pattern is empty; otherwise, <c>false</c>.</returns>
    public static bool MatchesRegex(string fileName, string? pattern)
    {
        if (string.IsNullOrWhiteSpace(pattern))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        try
        {
            var regex = RegexCache.GetOrAdd(pattern, static p => new Regex(p, RegexOptions.IgnoreCase | RegexOptions.Compiled, RegexTimeout));
            return regex.IsMatch(fileName);
        }
        catch (ArgumentException)
        {
            // Invalid regex pattern provided; treat as non-match
            return false;
        }
    }

    /// <summary>
    /// Determines whether a file path falls under any excluded folder or matches an excluded path.
    /// </summary>
    /// <param name="fullPath">The complete file or folder path.</param>
    /// <param name="excludePaths">Collection of paths to exclude.</param>
    /// <returns><c>true</c> if the path is excluded; otherwise, <c>false</c>.</returns>
    public static bool IsPathExcluded(string fullPath, IEnumerable<string>? excludePaths)
    {
        if (string.IsNullOrWhiteSpace(fullPath) || excludePaths == null)
        {
            return false;
        }

        string normalizedTarget = Path.GetFullPath(fullPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        foreach (var excludePath in excludePaths)
        {
            if (string.IsNullOrWhiteSpace(excludePath))
            {
                continue;
            }

            try
            {
                string normalizedExclude = Path.GetFullPath(excludePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                // Exact match
                if (string.Equals(normalizedTarget, normalizedExclude, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // Subdirectory match
                if (normalizedTarget.StartsWith(normalizedExclude + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            catch
            {
                // Ignore path formatting issues for individual exclusion entries
            }
        }

        return false;
    }

    private static string NormalizeExtension(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        string trimmed = extension.Trim();
        return trimmed.StartsWith('.') ? trimmed[1..].ToLowerInvariant() : trimmed.ToLowerInvariant();
    }
}
