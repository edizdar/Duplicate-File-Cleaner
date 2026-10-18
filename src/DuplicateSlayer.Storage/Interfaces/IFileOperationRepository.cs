using DuplicateSlayer.Core.Models;
using DuplicateSlayer.Storage.Entities;

namespace DuplicateSlayer.Storage.Interfaces;

/// <summary>
/// Repository contract for persisting and tracking executed file operations and reversible undo actions.
/// </summary>
public interface IFileOperationRepository
{
    /// <summary>
    /// Retrieves a file operation entity by its unique identifier.
    /// </summary>
    /// <param name="id">The operation identifier.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>The file operation entity if found; otherwise, null.</returns>
    Task<FileOperationEntity?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a new file operation entity to the audit history.
    /// </summary>
    /// <param name="entity">The entity to insert.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the insert operation.</returns>
    Task AddAsync(FileOperationEntity entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Adds a collection of file operation entities in a single atomic transaction.
    /// </summary>
    /// <param name="entities">The entities to insert.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the batch insert operation.</returns>
    Task AddRangeAsync(IEnumerable<FileOperationEntity> entities, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates an existing file operation entity in the database.
    /// </summary>
    /// <param name="entity">The updated entity.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the update operation.</returns>
    Task UpdateAsync(FileOperationEntity entity, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a file operation record by its identifier.
    /// </summary>
    /// <param name="id">The operation identifier to remove.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the delete operation.</returns>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves the most recent executed file operations up to the specified count limit.
    /// </summary>
    /// <param name="limit">The maximum number of operations to return. Defaults to 50.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A list of recent file operations ordered newest first.</returns>
    Task<IReadOnlyList<FileOperationEntity>> GetRecentOperationsAsync(int limit = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves all operations eligible for undo (i.e. not yet undone), ordered newest first.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A list of undoable file operations.</returns>
    Task<IReadOnlyList<FileOperationEntity>> GetUndoableOperationsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks the specified operation as undone and records the current timestamp.
    /// </summary>
    /// <param name="id">The identifier of the operation to revert.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>True if the operation was located and marked undone; otherwise, false.</returns>
    Task<bool> MarkAsUndoneAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all file operation history records.
    /// </summary>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the purge operation.</returns>
    Task ClearAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a domain <see cref="FileOperation"/> model directly to the repository.
    /// </summary>
    /// <param name="operation">The domain model to persist.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A task representing the save operation.</returns>
    Task SaveModelAsync(FileOperation operation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves recent operations converted to domain <see cref="FileOperation"/> models.
    /// </summary>
    /// <param name="limit">The maximum number of records to return.</param>
    /// <param name="cancellationToken">A cancellation token to observe.</param>
    /// <returns>A list of domain file operation models.</returns>
    Task<IReadOnlyList<FileOperation>> GetRecentModelsAsync(int limit = 50, CancellationToken cancellationToken = default);
}
