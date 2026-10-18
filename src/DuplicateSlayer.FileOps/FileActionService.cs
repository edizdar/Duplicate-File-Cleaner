using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;
using Microsoft.VisualBasic.FileIO;

namespace DuplicateSlayer.FileOps;

/// <summary>
/// Implements <see cref="IFileHandler"/> to execute reversible file actions including Recycle Bin deletion,
/// permanent deletion, folder relocations, and hard link substitutions.
/// </summary>
public sealed class FileActionService : IFileHandler
{
    private readonly IHardLinkService _hardLinkService;
    private readonly IUndoService? _undoService;
    private readonly string _undoBackupDirectory;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileActionService"/> class.
    /// </summary>
    /// <param name="hardLinkService">The hard link management service.</param>
    /// <param name="undoService">Optional undo tracking service.</param>
    /// <param name="customBackupDir">Optional custom directory path for permanent deletion backups.</param>
    public FileActionService(
        IHardLinkService? hardLinkService = null,
        IUndoService? undoService = null,
        string? customBackupDir = null)
    {
        _hardLinkService = hardLinkService ?? new HardLinkService();
        _undoService = undoService;
        _undoBackupDirectory = !string.IsNullOrWhiteSpace(customBackupDir)
            ? customBackupDir
            : Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "DuplicateSlayer",
                "UndoBackup");
    }

    /// <inheritdoc/>
    public async Task<FileOperation> ExecuteAsync(
        FileAction action,
        ScannedFile file,
        string? destination,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(file);
        ct.ThrowIfCancellationRequested();

        FileOperation op = action switch
        {
            FileAction.RecycleBin => await DeleteToRecycleBinAsync(file.FullPath, file.FileSize, ct).ConfigureAwait(false),
            FileAction.Delete => await DeletePermanentAsync(file.FullPath, file.FileSize, ct).ConfigureAwait(false),
            FileAction.MoveToFolder => await MoveToFolderAsync(file.FullPath, file.FileSize, destination ?? throw new ArgumentException("Destination folder must be provided for MoveToFolder action.", nameof(destination)), preserveStructure: false, baseDirectory: null, ct: ct).ConfigureAwait(false),
            FileAction.HardLink => await CreateHardLinkActionAsync(file.FullPath, file.FileSize, destination ?? throw new ArgumentException("Preserved target file must be provided for HardLink action.", nameof(destination)), ct).ConfigureAwait(false),
            FileAction.Rename => await RenameAsync(file.FullPath, file.FileSize, destination ?? throw new ArgumentException("Target new path must be provided for Rename action.", nameof(destination)), ct).ConfigureAwait(false),
            _ => throw new NotSupportedException($"Action '{action}' is not supported by {nameof(FileActionService)}.")
        };

        if (_undoService != null)
        {
            await _undoService.RecordOperationAsync(op, ct).ConfigureAwait(false);
        }

        return op;
    }

    /// <inheritdoc/>
    public async Task<bool> UndoAsync(FileOperation operation, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ct.ThrowIfCancellationRequested();

        if (operation.IsUndone)
        {
            return true;
        }

        bool success = false;
        switch (operation.Action)
        {
            case FileAction.MoveToFolder:
            case FileAction.Rename:
                if (!string.IsNullOrEmpty(operation.DestinationPath) && File.Exists(operation.DestinationPath))
                {
                    string? targetDir = Path.GetDirectoryName(operation.SourcePath);
                    if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    await ExecuteWithRetryAsync(() =>
                    {
                        File.Move(operation.DestinationPath, operation.SourcePath, overwrite: false);
                    }, operation.DestinationPath, ct).ConfigureAwait(false);
                    success = true;
                }
                break;

            case FileAction.Delete:
                if (!string.IsNullOrEmpty(operation.DestinationPath) && File.Exists(operation.DestinationPath))
                {
                    string? targetDir = Path.GetDirectoryName(operation.SourcePath);
                    if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    await ExecuteWithRetryAsync(() =>
                    {
                        File.Move(operation.DestinationPath, operation.SourcePath, overwrite: true);
                    }, operation.DestinationPath, ct).ConfigureAwait(false);
                    success = true;
                }
                break;

            case FileAction.RecycleBin:
                // If backup copy was stored in DestinationPath, restore from backup
                if (!string.IsNullOrEmpty(operation.DestinationPath) && File.Exists(operation.DestinationPath))
                {
                    string? targetDir = Path.GetDirectoryName(operation.SourcePath);
                    if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
                    {
                        Directory.CreateDirectory(targetDir);
                    }

                    await ExecuteWithRetryAsync(() =>
                    {
                        File.Move(operation.DestinationPath, operation.SourcePath, overwrite: true);
                    }, operation.DestinationPath, ct).ConfigureAwait(false);
                    success = true;
                }
                else
                {
                    // Items sent to RecycleBin via Shell API are in the system recycle bin
                    // Check if file is already back at source
                    success = File.Exists(operation.SourcePath);
                }
                break;

            case FileAction.HardLink:
                // Breaking the hard link at SourcePath: copy file over itself so it has independent storage
                if (File.Exists(operation.SourcePath))
                {
                    string tempBreak = operation.SourcePath + $".break_{Guid.NewGuid():N}.tmp";
                    await ExecuteWithRetryAsync(() =>
                    {
                        File.Copy(operation.SourcePath, tempBreak, overwrite: true);
                        File.Delete(operation.SourcePath);
                        File.Move(tempBreak, operation.SourcePath);
                    }, operation.SourcePath, ct).ConfigureAwait(false);
                    success = true;
                }
                break;
        }

        if (success)
        {
            operation.MarkUndone();
        }

        return success;
    }

    /// <summary>
    /// Executes a batch of file actions across multiple scanned files with progress notifications.
    /// </summary>
    /// <param name="action">The file action to perform on all files.</param>
    /// <param name="files">The scanned files to process.</param>
    /// <param name="destination">Destination directory or target path if required.</param>
    /// <param name="progress">Progress reporter receiving percent completion (0.0 to 100.0).</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A collection of completed <see cref="FileOperation"/> records.</returns>
    public async Task<IReadOnlyList<FileOperation>> ExecuteBatchAsync(
        FileAction action,
        IEnumerable<ScannedFile> files,
        string? destination = null,
        IProgress<double>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(files);
        var fileList = files.ToList();
        var operations = new List<FileOperation>(fileList.Count);

        for (int i = 0; i < fileList.Count; i++)
        {
            ct.ThrowIfCancellationRequested();

            var file = fileList[i];
            var op = await ExecuteAsync(action, file, destination, ct).ConfigureAwait(false);
            operations.Add(op);

            double percent = (double)(i + 1) / fileList.Count * 100.0;
            progress?.Report(percent);
        }

        return operations;
    }

    /// <summary>
    /// Sends a file to the Windows Recycle Bin using Microsoft.VisualBasic.FileIO.FileSystem.
    /// </summary>
    /// <param name="filePath">The path of the file to recycle.</param>
    /// <param name="fileSize">The file size in bytes (optional, queried if zero).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A recorded <see cref="FileOperation"/>.</returns>
    public Task<FileOperation> DeleteToRecycleBinAsync(string filePath, long fileSize = 0, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ct.ThrowIfCancellationRequested();

        return Task.Run(() =>
        {
            string fullPath = Path.GetFullPath(filePath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"File not found for deletion: '{fullPath}'", fullPath);
            }

            if (fileSize <= 0)
            {
                fileSize = new FileInfo(fullPath).Length;
            }

            // Create a safeguard copy in undo backup directory if undo service is active
            string? backupPath = null;
            if (_undoService != null)
            {
                backupPath = CreateUndoBackupCopy(fullPath);
            }

            ExecuteWithRetry(() =>
            {
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
                    fullPath,
                    UIOption.OnlyErrorDialogs,
                    RecycleOption.SendToRecycleBin);
            }, fullPath);

            return new FileOperation(FileAction.RecycleBin, fullPath, fileSize, backupPath);
        }, ct);
    }

    /// <summary>
    /// Permanently deletes a file from the disk, storing a temporary backup for undo if enabled.
    /// </summary>
    /// <param name="filePath">The file path to delete permanently.</param>
    /// <param name="fileSize">The file size in bytes (optional, queried if zero).</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A recorded <see cref="FileOperation"/>.</returns>
    public Task<FileOperation> DeletePermanentAsync(string filePath, long fileSize = 0, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ct.ThrowIfCancellationRequested();

        return Task.Run(() =>
        {
            string fullPath = Path.GetFullPath(filePath);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException($"File not found for permanent deletion: '{fullPath}'", fullPath);
            }

            if (fileSize <= 0)
            {
                fileSize = new FileInfo(fullPath).Length;
            }

            string? backupPath = null;
            if (_undoService != null)
            {
                backupPath = CreateUndoBackupCopy(fullPath);
            }

            ExecuteWithRetry(() =>
            {
                File.Delete(fullPath);
            }, fullPath);

            return new FileOperation(FileAction.Delete, fullPath, fileSize, backupPath);
        }, ct);
    }

    /// <summary>
    /// Moves a file to a destination directory, preserving directory structure if requested.
    /// </summary>
    /// <param name="filePath">The file path to relocate.</param>
    /// <param name="fileSize">The file size in bytes.</param>
    /// <param name="destinationFolder">The destination directory.</param>
    /// <param name="preserveStructure">Whether to replicate the source folder hierarchy under destination.</param>
    /// <param name="baseDirectory">Base folder from which the relative structure is calculated.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A recorded <see cref="FileOperation"/>.</returns>
    public Task<FileOperation> MoveToFolderAsync(
        string filePath,
        long fileSize,
        string destinationFolder,
        bool preserveStructure = false,
        string? baseDirectory = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationFolder);
        ct.ThrowIfCancellationRequested();

        return Task.Run(() =>
        {
            string fullSource = Path.GetFullPath(filePath);
            if (!File.Exists(fullSource))
            {
                throw new FileNotFoundException($"File not found for move: '{fullSource}'", fullSource);
            }

            if (fileSize <= 0)
            {
                fileSize = new FileInfo(fullSource).Length;
            }

            string targetDir = destinationFolder;
            if (preserveStructure && !string.IsNullOrEmpty(baseDirectory))
            {
                string relativePath = Path.GetRelativePath(baseDirectory, Path.GetDirectoryName(fullSource) ?? "");
                targetDir = Path.Combine(destinationFolder, relativePath);
            }

            Directory.CreateDirectory(targetDir);

            string fileName = Path.GetFileName(fullSource);
            string destinationFile = Path.Combine(targetDir, fileName);

            // Handle filename collision at destination by appending incremental counter
            if (File.Exists(destinationFile))
            {
                string nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
                string ext = Path.GetExtension(fileName);
                int count = 1;
                while (File.Exists(destinationFile))
                {
                    destinationFile = Path.Combine(targetDir, $"{nameWithoutExt} ({count++}){ext}");
                }
            }

            ExecuteWithRetry(() =>
            {
                File.Move(fullSource, destinationFile);
            }, fullSource);

            return new FileOperation(FileAction.MoveToFolder, fullSource, fileSize, destinationFile);
        }, ct);
    }

    /// <summary>
    /// Replaces the duplicate file with an NTFS hard link pointing to the preserved original file.
    /// </summary>
    /// <param name="duplicateFilePath">The duplicate file to be replaced with a link.</param>
    /// <param name="fileSize">The file size in bytes.</param>
    /// <param name="preservedFilePath">The preserved original file that the hard link will point to.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A recorded <see cref="FileOperation"/>.</returns>
    public async Task<FileOperation> CreateHardLinkActionAsync(
        string duplicateFilePath,
        long fileSize,
        string preservedFilePath,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(duplicateFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(preservedFilePath);
        ct.ThrowIfCancellationRequested();

        string fullDuplicate = Path.GetFullPath(duplicateFilePath);
        string fullPreserved = Path.GetFullPath(preservedFilePath);

        if (fileSize <= 0 && File.Exists(fullDuplicate))
        {
            fileSize = new FileInfo(fullDuplicate).Length;
        }

        await _hardLinkService.ReplaceWithHardLinkAsync(fullPreserved, fullDuplicate, ct).ConfigureAwait(false);

        return new FileOperation(FileAction.HardLink, fullDuplicate, fileSize, fullPreserved);
    }

    /// <summary>
    /// Renames a file to a new target path.
    /// </summary>
    /// <param name="filePath">Current file path.</param>
    /// <param name="fileSize">File size in bytes.</param>
    /// <param name="newFilePath">Target new file path.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A recorded <see cref="FileOperation"/>.</returns>
    public Task<FileOperation> RenameAsync(string filePath, long fileSize, string newFilePath, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(newFilePath);
        ct.ThrowIfCancellationRequested();

        return Task.Run(() =>
        {
            string fullSource = Path.GetFullPath(filePath);
            string fullTarget = Path.GetFullPath(newFilePath);

            if (!File.Exists(fullSource))
            {
                throw new FileNotFoundException($"File not found for rename: '{fullSource}'", fullSource);
            }

            if (fileSize <= 0)
            {
                fileSize = new FileInfo(fullSource).Length;
            }

            string? targetDir = Path.GetDirectoryName(fullTarget);
            if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            ExecuteWithRetry(() =>
            {
                File.Move(fullSource, fullTarget);
            }, fullSource);

            return new FileOperation(FileAction.Rename, fullSource, fileSize, fullTarget);
        }, ct);
    }

    /// <summary>
    /// Tests whether a given file is locked or in use by another running process.
    /// </summary>
    /// <param name="filePath">The file path to test.</param>
    /// <returns>True if locked or inaccessible; otherwise, false.</returns>
    public static bool IsFileLocked(string filePath)
    {
        if (!File.Exists(filePath))
        {
            return false;
        }

        try
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return true;
        }
        catch
        {
            return false;
        }
    }

    private string CreateUndoBackupCopy(string sourcePath)
    {
        try
        {
            Directory.CreateDirectory(_undoBackupDirectory);
            string backupFileName = $"{Guid.NewGuid():N}_{Path.GetFileName(sourcePath)}";
            string backupPath = Path.Combine(_undoBackupDirectory, backupFileName);
            File.Copy(sourcePath, backupPath, overwrite: true);
            return backupPath;
        }
        catch
        {
            return string.Empty;
        }
    }

    private static void ExecuteWithRetry(Action action, string filePath, int maxRetries = 3, int delayMs = 150)
    {
        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            try
            {
                action();
                return;
            }
            catch (IOException ex) when (attempt < maxRetries)
            {
                Thread.Sleep(delayMs * attempt);
            }
            catch (UnauthorizedAccessException ex) when (attempt < maxRetries)
            {
                Thread.Sleep(delayMs * attempt);
            }
            catch (Exception ex)
            {
                bool locked = IsFileLocked(filePath);
                throw new FileActionException(
                    $"File operation failed on '{filePath}'. Locked={locked}: {ex.Message}",
                    filePath,
                    locked,
                    ex);
            }
        }
    }

    private static async Task ExecuteWithRetryAsync(Action action, string filePath, CancellationToken ct, int maxRetries = 3, int delayMs = 150)
    {
        for (int attempt = 1; attempt <= maxRetries; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                action();
                return;
            }
            catch (IOException ex) when (attempt < maxRetries)
            {
                await Task.Delay(delayMs * attempt, ct).ConfigureAwait(false);
            }
            catch (UnauthorizedAccessException ex) when (attempt < maxRetries)
            {
                await Task.Delay(delayMs * attempt, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                bool locked = IsFileLocked(filePath);
                throw new FileActionException(
                    $"File operation failed on '{filePath}'. Locked={locked}: {ex.Message}",
                    filePath,
                    locked,
                    ex);
            }
        }
    }
}
