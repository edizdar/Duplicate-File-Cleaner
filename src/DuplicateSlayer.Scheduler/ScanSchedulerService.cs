using System.Collections.Concurrent;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;
using DuplicateSlayer.Scanning;

namespace DuplicateSlayer.Scheduler;

/// <summary>
/// Manages scheduled background file scanning tasks and automated execution.
/// </summary>
public class ScanSchedulerService : IScanSchedulerService, IDisposable
{
    private readonly ConcurrentDictionary<Guid, ScheduledTask> _tasks = new();
    private readonly IFileScanner _fileScanner;
    private readonly IFileComparer? _fileComparer;
    private readonly IScanHistoryService? _historyService;
    private PeriodicTimer? _timer;
    private CancellationTokenSource? _cts;
    private Task? _timerTask;

    public ScanSchedulerService(
        IFileScanner fileScanner,
        IFileComparer? fileComparer = null,
        IScanHistoryService? historyService = null)
    {
        _fileScanner = fileScanner;
        _fileComparer = fileComparer;
        _historyService = historyService;
    }

    public IReadOnlyList<ScheduledTask> GetScheduledTasks()
    {
        return _tasks.Values.ToList();
    }

    public Task AddScheduledTaskAsync(ScheduledTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        CalculateNextRunTime(task);
        _tasks[task.Id] = task;
        return Task.CompletedTask;
    }

    public Task RemoveScheduledTaskAsync(Guid taskId)
    {
        _tasks.TryRemove(taskId, out _);
        return Task.CompletedTask;
    }

    public Task SetTaskEnabledAsync(Guid taskId, bool enabled)
    {
        if (_tasks.TryGetValue(taskId, out var task))
        {
            task.IsEnabled = enabled;
            if (enabled) CalculateNextRunTime(task);
        }
        return Task.CompletedTask;
    }

    public async Task ExecuteTaskNowAsync(Guid taskId, CancellationToken ct = default)
    {
        if (!_tasks.TryGetValue(taskId, out var task)) return;

        task.LastRunTime = DateTime.UtcNow;
        try
        {
            var profile = new ScanProfile
            {
                Id = task.ProfileId,
                Name = $"Zamanlanmış: {task.Name}"
            };

            var files = await _fileScanner.ScanAsync(profile, null, ct);
            var scannedList = files.ToList();

            if (_fileComparer != null && scannedList.Count > 1)
            {
                var groups = await _fileComparer.CompareAsync(scannedList, profile, null, ct);
                var groupsList = groups.ToList();

                var result = new ScanResult
                {
                    ProfileId = task.ProfileId,
                    TotalFilesScanned = scannedList.Count,
                    TotalDuplicatesFound = groupsList.Sum(g => g.Files.Count - 1),
                    TotalSpaceSaveable = groupsList.Sum(g => g.SpaceSaveable)
                };

                if (_historyService != null)
                {
                    await _historyService.SaveScanResultAsync(result);
                }

                task.LastRunSummary = $"Tamamlandı: {result.TotalDuplicatesFound} kopya, {result.TotalFilesScanned} dosya.";
            }
            else
            {
                task.LastRunSummary = $"Tamamlandı: {scannedList.Count} dosya tarandı.";
            }
        }
        catch (Exception ex)
        {
            task.LastRunSummary = $"Hata: {ex.Message}";
        }
        finally
        {
            CalculateNextRunTime(task);
        }
    }

    public void StartScheduler()
    {
        if (_timer != null) return;

        _cts = new CancellationTokenSource();
        _timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        _timerTask = RunTimerLoopAsync(_cts.Token);
    }

    public void StopScheduler()
    {
        _cts?.Cancel();
        _timer?.Dispose();
        _timer = null;
    }

    private async Task RunTimerLoopAsync(CancellationToken ct)
    {
        try
        {
            while (await _timer!.WaitForNextTickAsync(ct))
            {
                var now = DateTime.UtcNow;
                var dueTasks = _tasks.Values
                    .Where(t => t.IsEnabled && t.NextRunTime.HasValue && t.NextRunTime.Value <= now)
                    .ToList();

                foreach (var task in dueTasks)
                {
                    if (ct.IsCancellationRequested) break;
                    await ExecuteTaskNowAsync(task.Id, ct);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on stop
        }
    }

    private static void CalculateNextRunTime(ScheduledTask task)
    {
        var baseTime = task.LastRunTime ?? DateTime.UtcNow;
        task.NextRunTime = task.Frequency switch
        {
            ScheduleFrequency.Daily => baseTime.AddDays(1),
            ScheduleFrequency.Weekly => baseTime.AddDays(7),
            ScheduleFrequency.Monthly => baseTime.AddMonths(1),
            ScheduleFrequency.CustomInterval => baseTime.Add(task.Interval),
            _ => baseTime.AddDays(7)
        };
    }

    public void Dispose()
    {
        StopScheduler();
        _cts?.Dispose();
    }
}
