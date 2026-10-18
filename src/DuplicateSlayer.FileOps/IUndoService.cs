using System.Collections.ObjectModel;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.FileOps;

/// <summary>
/// Abstraction for persistent storage of file operation audit logs.
/// </summary>
public interface IOperationHistoryRepository
{
    /// <summary>
    /// Saves a newly recorded file operation into persistent storage.
    /// </summary>
    /// <param name="operation">The operation record to persist.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    Task SaveAsync(FileOperation operation, CancellationToken ct = default);

    /// <summary>
    /// Updates an existing file operation record (such as marking it undone).
    /// </summary>
    /// <param name="operation">The operation record to update.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    Task UpdateAsync(FileOperation operation, CancellationToken ct = default);

    /// <summary>
    /// Loads all historical file operations ordered chronologically.
    /// </summary>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A collection of persisted operations.</returns>
    Task<IReadOnlyList<FileOperation>> GetAllAsync(CancellationToken ct = default);
}

/// <summary>
/// Manages the audit history of executed file operations and provides rollback/undo capabilities.
/// </summary>
public interface IUndoService
{
    /// <summary>
    /// Gets the chronological collection of recorded file operations.
    /// </summary>
    ObservableCollection<FileOperation> UndoHistory { get; }

    /// <summary>
    /// Gets a value indicating whether there are any operations eligible to be undone.
    /// </summary>
    bool CanUndo { get; }

    /// <summary>
    /// Records a newly executed file operation into in-memory history and persistence.
    /// </summary>
    /// <param name="operation">The operation record to track.</param>
    void RecordOperation(FileOperation operation);

    /// <summary>
    /// Asynchronously records a newly executed file operation.
    /// </summary>
    /// <param name="operation">The operation record to track.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    Task RecordOperationAsync(FileOperation operation, CancellationToken ct = default);

    /// <summary>
    /// Reverses the most recently executed, non-undone file operation.
    /// </summary>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>True if the operation was successfully reversed; otherwise, false.</returns>
    Task<bool> UndoLastOperationAsync(CancellationToken ct = default);

    /// <summary>
    /// Reverses a specific operation by its unique identifier.
    /// </summary>
    /// <param name="operationId">The unique ID of the operation to undo.</param>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>True if the operation was successfully reversed; otherwise, false.</returns>
    Task<bool> UndoOperationAsync(Guid operationId, CancellationToken ct = default);

    /// <summary>
    /// Initializes history by loading persisted records from the underlying repository.
    /// </summary>
    /// <param name="ct">A cancellation token to observe while waiting for the task to complete.</param>
    Task InitializeAsync(CancellationToken ct = default);

    /// <summary>
    /// Clears the in-memory undo history and cleans up undo backup files.
    /// </summary>
    void ClearHistory();
}
