namespace DuplicateSlayer.FileOps;

/// <summary>
/// Defines operations for creating and inspecting NTFS hard links.
/// </summary>
public interface IHardLinkService
{
    /// <summary>
    /// Checks whether an NTFS hard link can be established between source and target paths.
    /// </summary>
    /// <param name="sourceFile">The existing source file path.</param>
    /// <param name="targetFile">The candidate target file path where the link will point to source.</param>
    /// <param name="reason">A human-readable reason if the link cannot be created; otherwise, null.</param>
    /// <returns>True if a hard link can be created; otherwise, false.</returns>
    bool CanCreateHardLink(string sourceFile, string targetFile, out string? reason);

    /// <summary>
    /// Creates a hard link at the specified target path pointing to the existing file.
    /// </summary>
    /// <param name="linkPath">The new link path to create.</param>
    /// <param name="existingFilePath">The existing file path.</param>
    /// <returns>True if the hard link was successfully created; otherwise, false.</returns>
    bool CreateHardLink(string linkPath, string existingFilePath);

    /// <summary>
    /// Asynchronously creates a hard link at the specified target path pointing to the existing file.
    /// </summary>
    /// <param name="linkPath">The new link path to create.</param>
    /// <param name="existingFilePath">The existing file path.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task representing the asynchronous operation, returning true if created.</returns>
    Task<bool> CreateHardLinkAsync(string linkPath, string existingFilePath, CancellationToken ct = default);

    /// <summary>
    /// Keeps the source file and safely replaces the target file with a hard link pointing to the source file.
    /// </summary>
    /// <param name="sourceFile">The preserved source file.</param>
    /// <param name="targetFile">The file to be replaced by the hard link.</param>
    /// <returns>True if the target file was successfully replaced with a hard link; otherwise, false.</returns>
    bool ReplaceWithHardLink(string sourceFile, string targetFile);

    /// <summary>
    /// Asynchronously keeps the source file and replaces the target file with a hard link pointing to the source file.
    /// </summary>
    /// <param name="sourceFile">The preserved source file.</param>
    /// <param name="targetFile">The file to be replaced by the hard link.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task representing the asynchronous operation, returning true if replaced.</returns>
    Task<bool> ReplaceWithHardLinkAsync(string sourceFile, string targetFile, CancellationToken ct = default);

    /// <summary>
    /// Retrieves the number of hard links pointing to the underlying MFT file record.
    /// </summary>
    /// <param name="filePath">The path of the file to inspect.</param>
    /// <returns>The number of hard links (1 for normal unlinked files, >1 if linked).</returns>
    int GetHardLinkCount(string filePath);

    /// <summary>
    /// Asynchronously retrieves the number of hard links pointing to the file.
    /// </summary>
    /// <param name="filePath">The path of the file to inspect.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task representing the asynchronous operation, returning the link count.</returns>
    Task<int> GetHardLinkCountAsync(string filePath, CancellationToken ct = default);
}
