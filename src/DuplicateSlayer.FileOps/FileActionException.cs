namespace DuplicateSlayer.FileOps;

/// <summary>
/// Exception thrown when a file manipulation or undo action fails.
/// </summary>
public class FileActionException : Exception
{
    /// <summary>
    /// Gets the path of the file involved in the failed operation.
    /// </summary>
    public string? FilePath { get; }

    /// <summary>
    /// Gets a value indicating whether the failure was caused by the file being locked or in use by another process.
    /// </summary>
    public bool IsFileLocked { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="FileActionException"/> class.
    /// </summary>
    /// <param name="message">The descriptive error message.</param>
    /// <param name="filePath">The file path involved in the error.</param>
    /// <param name="isFileLocked">Indicates whether the file was locked or in use.</param>
    /// <param name="innerException">The underlying exception that caused the failure.</param>
    public FileActionException(string message, string? filePath = null, bool isFileLocked = false, Exception? innerException = null)
        : base(message, innerException)
    {
        FilePath = filePath;
        IsFileLocked = isFileLocked;
    }
}
