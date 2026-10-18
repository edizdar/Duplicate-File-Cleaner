namespace DuplicateSlayer.Scheduler;

/// <summary>
/// Contract for managing and executing recurring scheduled scans.
/// </summary>
public interface IScanSchedulerService
{
    IReadOnlyList<ScheduledTask> GetScheduledTasks();
    Task AddScheduledTaskAsync(ScheduledTask task);
    Task RemoveScheduledTaskAsync(Guid taskId);
    Task SetTaskEnabledAsync(Guid taskId, bool enabled);
    Task ExecuteTaskNowAsync(Guid taskId, CancellationToken ct = default);
    void StartScheduler();
    void StopScheduler();
}
