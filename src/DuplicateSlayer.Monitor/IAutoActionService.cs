using System.Collections.ObjectModel;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.FileOps;

namespace DuplicateSlayer.Monitor;

/// <summary>
/// Specifies the automated response to take when a duplicate file is detected.
/// </summary>
public enum AutoActionMode
{
    /// <summary>
    /// Displays a system notification alerting the user without modifying files.
    /// </summary>
    Notify = 0,

    /// <summary>
    /// Automatically moves the newly created duplicate into a quarantine/archive folder.
    /// </summary>
    MoveToFolder = 1,

    /// <summary>
    /// Automatically deletes the newly created duplicate (to Recycle Bin or permanently).
    /// </summary>
    Delete = 2,

    /// <summary>
    /// Silently ignores the duplicate detection event.
    /// </summary>
    Ignore = 3
}

/// <summary>
/// Configuration options defining automatic duplicate response policies.
/// </summary>
public sealed class AutoActionRule
{
    /// <summary>
    /// Gets or sets the automated resolution mode.
    /// </summary>
    public AutoActionMode Mode { get; set; } = AutoActionMode.Notify;

    /// <summary>
    /// Gets or sets the target quarantine directory when <see cref="Mode"/> is set to <see cref="AutoActionMode.MoveToFolder"/>.
    /// </summary>
    public string? TargetQuarantineFolder { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether file deletion is permanent (true) or sent to the Recycle Bin (false).
    /// </summary>
    public bool PermanentDelete { get; set; }

    /// <summary>
    /// Gets or sets the minimum file size in bytes to qualify for automatic actions.
    /// </summary>
    public long MinFileSizeThreshold { get; set; }

    /// <summary>
    /// Gets the list of path or filename glob patterns to exclude from automated actions.
    /// </summary>
    public List<string> ExcludePatterns { get; } = [];
}

/// <summary>
/// Represents an immutable audit record of an automated action executed upon duplicate detection.
/// </summary>
public sealed record AutoActionLogEntry(
    Guid Id,
    DateTime Timestamp,
    AutoActionMode ActionTaken,
    string NewFile,
    string ExistingFile,
    long FileSize,
    string Details,
    bool Success,
    string? ErrorMessage = null);

/// <summary>
/// Defines automatic response handling when real-time duplicate events occur.
/// </summary>
public interface IAutoActionService
{
    /// <summary>
    /// Gets the active configuration rules for automatic duplicate resolution.
    /// </summary>
    AutoActionRule Options { get; }

    /// <summary>
    /// Gets the observable audit history of all automated actions executed.
    /// </summary>
    ObservableCollection<AutoActionLogEntry> ActionLogs { get; }

    /// <summary>
    /// Occurs immediately after an automated action has been executed and logged.
    /// </summary>
    event EventHandler<AutoActionLogEntry>? ActionExecuted;

    /// <summary>
    /// Synchronously processes a detected duplicate according to configured policies.
    /// </summary>
    /// <param name="newFile">The newly detected duplicate file path.</param>
    /// <param name="existingFile">The existing matching file path.</param>
    void ProcessDetectedDuplicate(string newFile, string existingFile);

    /// <summary>
    /// Asynchronously processes a detected duplicate according to configured policies.
    /// </summary>
    /// <param name="newFile">The newly detected duplicate file path.</param>
    /// <param name="existingFile">The existing matching file path.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A recorded audit log entry.</returns>
    Task<AutoActionLogEntry> ProcessDetectedDuplicateAsync(string newFile, string existingFile, CancellationToken ct = default);

    /// <summary>
    /// Clears the recorded action logs.
    /// </summary>
    void ClearLogs();
}
