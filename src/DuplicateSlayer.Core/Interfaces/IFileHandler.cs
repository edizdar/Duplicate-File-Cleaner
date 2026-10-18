using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.Core.Interfaces;

/// <summary>
/// Executes file operations (such as deletion, moving, hard linking, or renaming) and supports undo capabilities.
/// </summary>
public interface IFileHandler
{
    /// <summary>
    /// Executes the specified file action on a scanned file, returning an operation record for auditing and undo tracking.
    /// </summary>
    /// <param name="action">The file action to perform.</param>
    /// <param name="file">The target scanned file to operate upon.</param>
    /// <param name="destination">The destination folder or target path for actions requiring a destination (e.g. Move or Rename).</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous execution, returning a recorded <see cref="FileOperation"/>.</returns>
    Task<FileOperation> ExecuteAsync(FileAction action, ScannedFile file, string? destination, CancellationToken ct);

    /// <summary>
    /// Reverses a previously recorded file operation (e.g. restoring a deleted or moved file).
    /// </summary>
    /// <param name="operation">The historical file operation to undo.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous undo operation, yielding true if successfully restored; otherwise, false.</returns>
    Task<bool> UndoAsync(FileOperation operation, CancellationToken ct);
}
