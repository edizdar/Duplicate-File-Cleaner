using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using DuplicateSlayer.FileOps;

namespace DuplicateSlayer.Monitor;

/// <summary>
/// Implements <see cref="IAutoActionService"/> executing automated resolution policies (Notify, MoveToFolder,
/// Delete, or Ignore) on detected duplicates and recording detailed execution logs.
/// </summary>
public sealed class AutoActionService : IAutoActionService
{
    private readonly FileActionService _fileActionService;
    private readonly INotificationService? _notificationService;
    private readonly object _logLock = new();

    /// <inheritdoc/>
    public AutoActionRule Options { get; }

    /// <inheritdoc/>
    public ObservableCollection<AutoActionLogEntry> ActionLogs { get; } = [];

    /// <inheritdoc/>
    public event EventHandler<AutoActionLogEntry>? ActionExecuted;

    /// <summary>
    /// Initializes a new instance of the <see cref="AutoActionService"/> class.
    /// </summary>
    /// <param name="fileActionService">The service executing file operations.</param>
    /// <param name="notificationService">Optional notification service for alert dispatches.</param>
    /// <param name="options">Optional preconfigured automated action rules.</param>
    public AutoActionService(
        FileActionService fileActionService,
        INotificationService? notificationService = null,
        AutoActionRule? options = null)
    {
        _fileActionService = fileActionService ?? throw new ArgumentNullException(nameof(fileActionService));
        _notificationService = notificationService;
        Options = options ?? new AutoActionRule();
    }

    /// <inheritdoc/>
    public void ProcessDetectedDuplicate(string newFile, string existingFile)
    {
        ProcessDetectedDuplicateAsync(newFile, existingFile, CancellationToken.None).GetAwaiter().GetResult();
    }

    /// <inheritdoc/>
    public async Task<AutoActionLogEntry> ProcessDetectedDuplicateAsync(
        string newFile,
        string existingFile,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newFile);
        ArgumentException.ThrowIfNullOrWhiteSpace(existingFile);
        ct.ThrowIfCancellationRequested();

        long fileSize = 0;
        if (File.Exists(newFile))
        {
            try
            {
                fileSize = new FileInfo(newFile).Length;
            }
            catch
            {
                // File might be transiently locked
            }
        }

        // Check size threshold
        if (Options.MinFileSizeThreshold > 0 && fileSize < Options.MinFileSizeThreshold)
        {
            var ignoredLog = CreateAndRecordLog(
                AutoActionMode.Ignore,
                newFile,
                existingFile,
                fileSize,
                $"Ignored because file size ({fileSize} bytes) is below minimum threshold ({Options.MinFileSizeThreshold} bytes).",
                success: true);
            return ignoredLog;
        }

        // Check exclusions
        if (IsPathExcluded(newFile) || IsPathExcluded(existingFile))
        {
            var excludedLog = CreateAndRecordLog(
                AutoActionMode.Ignore,
                newFile,
                existingFile,
                fileSize,
                "Ignored because file matches an active exclusion pattern.",
                success: true);
            return excludedLog;
        }

        AutoActionLogEntry logEntry;
        try
        {
            switch (Options.Mode)
            {
                case AutoActionMode.Notify:
                    _notificationService?.ShowDuplicateFoundNotification(newFile, existingFile, fileSize);
                    logEntry = CreateAndRecordLog(
                        AutoActionMode.Notify,
                        newFile,
                        existingFile,
                        fileSize,
                        "Dispatched notification to user.",
                        success: true);
                    break;

                case AutoActionMode.MoveToFolder:
                    string quarantineDir = Options.TargetQuarantineFolder ?? Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "DuplicateSlayer",
                        "Quarantine");

                    await _fileActionService.MoveToFolderAsync(newFile, fileSize, quarantineDir, preserveStructure: false, ct: ct)
                        .ConfigureAwait(false);

                    logEntry = CreateAndRecordLog(
                        AutoActionMode.MoveToFolder,
                        newFile,
                        existingFile,
                        fileSize,
                        $"Moved file to quarantine folder: '{quarantineDir}'.",
                        success: true);
                    break;

                case AutoActionMode.Delete:
                    if (Options.PermanentDelete)
                    {
                        await _fileActionService.DeletePermanentAsync(newFile, fileSize, ct).ConfigureAwait(false);
                        logEntry = CreateAndRecordLog(
                            AutoActionMode.Delete,
                            newFile,
                            existingFile,
                            fileSize,
                            "Permanently deleted duplicate file.",
                            success: true);
                    }
                    else
                    {
                        await _fileActionService.DeleteToRecycleBinAsync(newFile, fileSize, ct).ConfigureAwait(false);
                        logEntry = CreateAndRecordLog(
                            AutoActionMode.Delete,
                            newFile,
                            existingFile,
                            fileSize,
                            "Sent duplicate file to Windows Recycle Bin.",
                            success: true);
                    }
                    break;

                case AutoActionMode.Ignore:
                default:
                    logEntry = CreateAndRecordLog(
                        AutoActionMode.Ignore,
                        newFile,
                        existingFile,
                        fileSize,
                        "Silently ignored duplicate as configured.",
                        success: true);
                    break;
            }
        }
        catch (Exception ex)
        {
            logEntry = CreateAndRecordLog(
                Options.Mode,
                newFile,
                existingFile,
                fileSize,
                $"Action '{Options.Mode}' failed: {ex.Message}",
                success: false,
                errorMessage: ex.Message);
        }

        return logEntry;
    }

    /// <inheritdoc/>
    public void ClearLogs()
    {
        lock (_logLock)
        {
            ActionLogs.Clear();
        }
    }

    private AutoActionLogEntry CreateAndRecordLog(
        AutoActionMode actionTaken,
        string newFile,
        string existingFile,
        long fileSize,
        string details,
        bool success,
        string? errorMessage = null)
    {
        var entry = new AutoActionLogEntry(
            Id: Guid.NewGuid(),
            Timestamp: DateTime.UtcNow,
            ActionTaken: actionTaken,
            NewFile: newFile,
            ExistingFile: existingFile,
            FileSize: fileSize,
            Details: details,
            Success: success,
            ErrorMessage: errorMessage);

        lock (_logLock)
        {
            ActionLogs.Add(entry);
        }

        ActionExecuted?.Invoke(this, entry);
        return entry;
    }

    private bool IsPathExcluded(string path)
    {
        if (Options.ExcludePatterns.Count == 0 || string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        foreach (var pattern in Options.ExcludePatterns)
        {
            if (string.IsNullOrWhiteSpace(pattern))
            {
                continue;
            }

            try
            {
                string regexPattern = Regex.Escape(pattern).Replace(@"\*", ".*").Replace(@"\?", ".");
                if (Regex.IsMatch(path, $"^{regexPattern}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                {
                    return true;
                }
            }
            catch
            {
                // Ignore pattern syntax issues
            }
        }

        return false;
    }
}
