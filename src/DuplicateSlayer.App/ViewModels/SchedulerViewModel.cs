using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.Scheduler;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// Dedicated ViewModel for managing recurring scheduled scans.
/// </summary>
public partial class SchedulerViewModel : ObservableObject
{
    private readonly IScanSchedulerService _schedulerService;

    [ObservableProperty]
    private ObservableCollection<ScheduledTask> _tasks = new();

    [ObservableProperty]
    private string _newTaskName = "Haftalık Temizlik Taraması";

    [ObservableProperty]
    private ScheduleFrequency _selectedFrequency = ScheduleFrequency.Weekly;

    [ObservableProperty]
    private string _schedulerStatus = "Zamanlayıcı aktif durumda.";

    public Array AvailableFrequencies => Enum.GetValues(typeof(ScheduleFrequency));

    public SchedulerViewModel(IScanSchedulerService schedulerService)
    {
        _schedulerService = schedulerService;
        _schedulerService.StartScheduler();
        LoadTasks();
    }

    private void LoadTasks()
    {
        var existing = _schedulerService.GetScheduledTasks();
        Tasks = new ObservableCollection<ScheduledTask>(existing);

        if (Tasks.Count == 0)
        {
            // Seed default weekly scan task
            var defaultTask = new ScheduledTask
            {
                Name = "Haftalık İndirilenler Taraması",
                Frequency = ScheduleFrequency.Weekly,
                IsEnabled = true,
                LastRunSummary = "Henüz çalıştırılmadı."
            };
            _schedulerService.AddScheduledTaskAsync(defaultTask);
            Tasks.Add(defaultTask);
        }
    }

    [RelayCommand]
    private async Task AddTaskAsync()
    {
        if (string.IsNullOrWhiteSpace(NewTaskName)) return;

        var task = new ScheduledTask
        {
            Name = NewTaskName,
            Frequency = SelectedFrequency,
            IsEnabled = true,
            LastRunSummary = "Zamanlandı."
        };

        await _schedulerService.AddScheduledTaskAsync(task);
        Tasks.Add(task);
        NewTaskName = "";
    }

    [RelayCommand]
    private async Task RemoveTaskAsync(ScheduledTask task)
    {
        await _schedulerService.RemoveScheduledTaskAsync(task.Id);
        Tasks.Remove(task);
    }

    [RelayCommand]
    private async Task RunTaskNowAsync(ScheduledTask task)
    {
        SchedulerStatus = $"'{task.Name}' hemen çalıştırılıyor...";
        await _schedulerService.ExecuteTaskNowAsync(task.Id);
        SchedulerStatus = $"'{task.Name}' tamamlandı.";
    }
}
