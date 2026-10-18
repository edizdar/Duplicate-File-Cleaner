namespace DuplicateSlayer.Monitor;

/// <summary>
/// Event arguments providing details when a potential duplicate file is detected by real-time monitoring.
/// </summary>
public sealed class PotentialDuplicateEventArgs : EventArgs
{
    /// <summary>
    /// Gets the path of the newly detected or modified file.
    /// </summary>
    public string NewFile { get; }

    /// <summary>
    /// Gets the path of the existing matching duplicate file.
    /// </summary>
    public string ExistingFile { get; }

    /// <summary>
    /// Gets the size in bytes of the duplicate files.
    /// </summary>
    public long FileSize { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="PotentialDuplicateEventArgs"/> class.
    /// </summary>
    /// <param name="newFile">The newly created or changed file.</param>
    /// <param name="existingFile">The existing file match.</param>
    /// <param name="fileSize">The file size in bytes.</param>
    public PotentialDuplicateEventArgs(string newFile, string existingFile, long fileSize)
    {
        NewFile = newFile;
        ExistingFile = existingFile;
        FileSize = fileSize;
    }
}

/// <summary>
/// Defines real-time directory monitoring capabilities detecting duplicate files as they are created.
/// </summary>
public interface IFileWatcherService : IDisposable
{
    /// <summary>
    /// Gets a value indicating whether active directory watching is running.
    /// </summary>
    bool IsWatching { get; }

    /// <summary>
    /// Gets the list of directory paths currently being monitored.
    /// </summary>
    IReadOnlyList<string> WatchedPaths { get; }

    /// <summary>
    /// Occurs when a newly created or modified file matches an existing file.
    /// </summary>
    event Action<string, string>? OnPotentialDuplicate;

    /// <summary>
    /// Strongly-typed event triggered when a duplicate file is detected.
    /// </summary>
    event EventHandler<PotentialDuplicateEventArgs>? PotentialDuplicateDetected;

    /// <summary>
    /// Starts watching the specified directories for file changes.
    /// </summary>
    /// <param name="paths">The collection of directory paths to watch.</param>
    void StartWatching(IEnumerable<string> paths);

    /// <summary>
    /// Stops watching all monitored directories and releases file system watchers.
    /// </summary>
    void StopWatching();
}
