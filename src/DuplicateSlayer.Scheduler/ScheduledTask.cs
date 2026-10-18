namespace DuplicateSlayer.Scheduler;

/// <summary>
/// Represents the frequency recurrence for a scheduled scan.
/// </summary>
public enum ScheduleFrequency
{
    Daily,
    Weekly,
    Monthly,
    OnStartup,
    CustomInterval
}

/// <summary>
/// Represents a configured scheduled scan job.
/// </summary>
public class ScheduledTask
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public Guid ProfileId { get; set; }
    public ScheduleFrequency Frequency { get; set; } = ScheduleFrequency.Weekly;
    public TimeSpan Interval { get; set; } = TimeSpan.FromDays(7);
    public DateTime? NextRunTime { get; set; }
    public DateTime? LastRunTime { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool RunSilently { get; set; } = true;
    public bool SendNotificationOnCompletion { get; set; } = true;
    public string? LastRunSummary { get; set; }
}
