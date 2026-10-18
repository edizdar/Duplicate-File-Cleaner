using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.FileOps;

/// <summary>
/// Provides a comprehensive undo management system tracking file operations and executing reversions.
/// </summary>
public sealed class UndoService : IUndoService, INotifyPropertyChanged
{
    private readonly IFileHandler? _fileHandler;
    private readonly IOperationHistoryRepository? _repository;
    private readonly object _lock = new();

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <inheritdoc/>
    public ObservableCollection<FileOperation> UndoHistory { get; } = [];

    /// <inheritdoc/>
    public bool CanUndo
    {
        get
        {
            lock (_lock)
            {
                return UndoHistory.Any(static op => !op.IsUndone);
            }
        }
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="UndoService"/> class.
    /// </summary>
    /// <param name="fileHandler">Optional file handler for executing reverse operations.</param>
    /// <param name="repository">Optional persistent repository for operation history.</param>
    public UndoService(
        IFileHandler? fileHandler = null,
        IOperationHistoryRepository? repository = null)
    {
        _fileHandler = fileHandler;
        _repository = repository;
        UndoHistory.CollectionChanged += (_, _) => OnPropertyChanged(nameof(CanUndo));
    }

    /// <inheritdoc/>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        if (_repository == null)
        {
            return;
        }

        var loaded = await _repository.GetAllAsync(ct).ConfigureAwait(false);
        lock (_lock)
        {
            UndoHistory.Clear();
            foreach (var op in loaded)
            {
                UndoHistory.Add(op);
            }
        }

        OnPropertyChanged(nameof(CanUndo));
    }

    /// <inheritdoc/>
    public void RecordOperation(FileOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);

        lock (_lock)
        {
            UndoHistory.Add(operation);
        }

        OnPropertyChanged(nameof(CanUndo));

        if (_repository != null)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _repository.SaveAsync(operation).ConfigureAwait(false);
                }
                catch
                {
                    // History in memory remains intact even if storage fails
                }
            });
        }
    }

    /// <inheritdoc/>
    public async Task RecordOperationAsync(FileOperation operation, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ct.ThrowIfCancellationRequested();

        lock (_lock)
        {
            UndoHistory.Add(operation);
        }

        OnPropertyChanged(nameof(CanUndo));

        if (_repository != null)
        {
            await _repository.SaveAsync(operation, ct).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> UndoLastOperationAsync(CancellationToken ct = default)
    {
        FileOperation? targetOperation;
        lock (_lock)
        {
            targetOperation = UndoHistory.LastOrDefault(static op => !op.IsUndone);
        }

        if (targetOperation == null)
        {
            return false;
        }

        return await UndoOperationAsync(targetOperation.Id, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<bool> UndoOperationAsync(Guid operationId, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();

        FileOperation? operation;
        lock (_lock)
        {
            operation = UndoHistory.FirstOrDefault(op => op.Id == operationId);
        }

        if (operation == null || operation.IsUndone)
        {
            return false;
        }

        bool success;
        if (_fileHandler != null)
        {
            success = await _fileHandler.UndoAsync(operation, ct).ConfigureAwait(false);
        }
        else
        {
            success = await ExecuteDirectUndoAsync(operation, ct).ConfigureAwait(false);
        }

        if (success)
        {
            operation.MarkUndone();
            OnPropertyChanged(nameof(CanUndo));

            if (_repository != null)
            {
                await _repository.UpdateAsync(operation, ct).ConfigureAwait(false);
            }
        }

        return success;
    }

    /// <inheritdoc/>
    public void ClearHistory()
    {
        lock (_lock)
        {
            UndoHistory.Clear();
        }

        OnPropertyChanged(nameof(CanUndo));
    }

    private static Task<bool> ExecuteDirectUndoAsync(FileOperation operation, CancellationToken ct)
    {
        return Task.Run(() =>
        {
            ct.ThrowIfCancellationRequested();

            switch (operation.Action)
            {
                case FileAction.MoveToFolder:
                case FileAction.Rename:
                    if (!string.IsNullOrEmpty(operation.DestinationPath) && File.Exists(operation.DestinationPath))
                    {
                        string? sourceDir = Path.GetDirectoryName(operation.SourcePath);
                        if (!string.IsNullOrEmpty(sourceDir) && !Directory.Exists(sourceDir))
                        {
                            Directory.CreateDirectory(sourceDir);
                        }

                        File.Move(operation.DestinationPath, operation.SourcePath, overwrite: false);
                        return true;
                    }
                    return false;

                case FileAction.Delete:
                case FileAction.RecycleBin:
                    // If a backup exists at destination path, restore it
                    if (!string.IsNullOrEmpty(operation.DestinationPath) && File.Exists(operation.DestinationPath))
                    {
                        string? sourceDir = Path.GetDirectoryName(operation.SourcePath);
                        if (!string.IsNullOrEmpty(sourceDir) && !Directory.Exists(sourceDir))
                        {
                            Directory.CreateDirectory(sourceDir);
                        }

                        File.Move(operation.DestinationPath, operation.SourcePath, overwrite: true);
                        return true;
                    }

                    // Otherwise if file already exists at source, consider restored
                    return File.Exists(operation.SourcePath);

                case FileAction.HardLink:
                    // Breaking link: clone target file back to separate copy
                    if (File.Exists(operation.SourcePath))
                    {
                        string tempCopy = operation.SourcePath + $".undobreak_{Guid.NewGuid():N}.tmp";
                        File.Copy(operation.SourcePath, tempCopy, overwrite: true);
                        File.Delete(operation.SourcePath);
                        File.Move(tempCopy, operation.SourcePath);
                        return true;
                    }
                    return false;

                default:
                    return false;
            }
        }, ct);
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
