using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.Monitor;

namespace DuplicateSlayer.App.ViewModels;

public record ActivityLogEntry(DateTime Timestamp, string EventType, string FilePath, string StatusColor);

/// <summary>
/// Dedicated ViewModel for real-time background folder monitoring.
/// </summary>
public partial class FileWatcherViewModel : ObservableObject
{
    private readonly IFileWatcherService _watcherService;
    private readonly INotificationService _notificationService;

    [ObservableProperty]
    private ObservableCollection<string> _monitoredFolders = new();

    [ObservableProperty]
    private ObservableCollection<ActivityLogEntry> _activityLogs = new();

    [ObservableProperty]
    private bool _isMonitoring;

    [ObservableProperty]
    private string _monitoringStatus = "İzleme pasif. Klasör ekleyip izlemeyi başlatabilirsiniz.";

    [ObservableProperty]
    private string _selectedAutoAction = "Yalnızca Bildirim Gönder";

    public string[] AvailableAutoActions => new[]
    {
        "Yalnızca Bildirim Gönder",
        "Kopya Dosyayı Otomatik Karantinaya Taşı",
        "Kopya Dosyayı Çöp Kutusuna Gönder",
        "İşlem Yapma (Yalnızca Günlüğe Kaydet)"
    };

    public FileWatcherViewModel(IFileWatcherService watcherService, INotificationService notificationService)
    {
        _watcherService = watcherService;
        _notificationService = notificationService;

        // Default to user's Downloads folder as typical source of duplicates
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(downloads))
            MonitoredFolders.Add(downloads);

        _watcherService.PotentialDuplicateDetected += OnDuplicateDetected;
    }

    private void OnDuplicateDetected(object? sender, PotentialDuplicateEventArgs e)
    {
        App.Current.Dispatcher.Invoke(() =>
        {
            ActivityLogs.Insert(0, new ActivityLogEntry(
                DateTime.Now,
                "⚠️ Kopya Dosya Algılandı",
                $"{Path.GetFileName(e.NewFile)} == {Path.GetFileName(e.ExistingFile)}",
                "#F38BA8")); // Red

            _notificationService.ShowDuplicateFoundNotification(e.NewFile, e.ExistingFile, e.FileSize);
        });
    }

    [RelayCommand]
    private void AddFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "İzlenecek Klasörü Seçin" };
        if (dialog.ShowDialog() == true && !MonitoredFolders.Contains(dialog.FolderName))
        {
            MonitoredFolders.Add(dialog.FolderName);
            if (IsMonitoring)
            {
                _watcherService.StartWatching(MonitoredFolders);
            }
        }
    }

    [RelayCommand]
    private void RemoveFolder(string path)
    {
        MonitoredFolders.Remove(path);
        if (IsMonitoring)
        {
            _watcherService.StartWatching(MonitoredFolders);
        }
    }

    [RelayCommand]
    private void ToggleMonitoring()
    {
        if (IsMonitoring)
        {
            _watcherService.StopWatching();
            IsMonitoring = false;
            MonitoringStatus = "İzleme durduruldu.";
            ActivityLogs.Insert(0, new ActivityLogEntry(DateTime.Now, "🛑 Sistem Durduruldu", "Gerçek zamanlı izleme kapatıldı.", "#A6ADC8"));
        }
        else
        {
            if (MonitoredFolders.Count == 0)
            {
                MonitoringStatus = "⚠️ En az bir klasör ekleyin!";
                return;
            }

            _watcherService.StartWatching(MonitoredFolders);
            IsMonitoring = true;
            MonitoringStatus = $"🟢 {MonitoredFolders.Count} klasör gerçek zamanlı izleniyor.";
            ActivityLogs.Insert(0, new ActivityLogEntry(DateTime.Now, "🚀 İzleme Başlatıldı", $"{MonitoredFolders.Count} klasör izleniyor.", "#A6E3A1"));
        }
    }

    [RelayCommand]
    private void ClearLogs() => ActivityLogs.Clear();
}
