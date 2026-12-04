using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Helpers;
using DuplicateSlayer.Core.Interfaces;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// Dashboard ViewModel showing overview statistics and recent scans.
/// </summary>
public partial class DashboardViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;
    private readonly IScanHistoryService? _historyService;

    [ObservableProperty]
    private long _totalScans;

    [ObservableProperty]
    private long _totalDuplicatesFound;

    [ObservableProperty]
    private long _totalSpaceSaved;

    [ObservableProperty]
    private string _formattedSpaceSaved = "0 B";

    [ObservableProperty]
    private ObservableCollection<RecentScanItem> _recentScans = new();

    [ObservableProperty]
    private ObservableCollection<QuickStatItem> _quickStats = new();

    public DashboardViewModel(
        NavigationService navigationService,
        IScanHistoryService? historyService = null)
    {
        _navigationService = navigationService;
        _historyService = historyService;
        UpdateStatCards(0, 0, 0, 0);
        _ = LoadDashboardDataAsync();
    }

    private async Task LoadDashboardDataAsync()
    {
        if (_historyService == null) return;

        try
        {
            var history = (await _historyService.GetHistoryAsync(50)).ToList();
            long scans = history.Count;
            long duplicates = history.Sum(h => h.TotalDuplicatesFound);
            long spaceBytes = history.Sum(h => h.TotalDuplicateSize);

            TotalScans = scans;
            TotalDuplicatesFound = duplicates;
            TotalSpaceSaved = spaceBytes;
            FormattedSpaceSaved = ByteSizeFormatter.Format(spaceBytes);

            UpdateStatCards(scans, duplicates, spaceBytes, 0);

            RecentScans.Clear();
            foreach (var h in history.Take(10))
            {
                RecentScans.Add(new RecentScanItem(
                    $"Tarama ({h.TotalFilesScanned:N0} dosya)",
                    h.StartTime.ToLocalTime(),
                    (int)h.TotalDuplicatesFound,
                    h.TotalDuplicateSize,
                    h.State.ToString()));
            }
        }
        catch
        {
            // Keep default stats if DB is unavailable
        }
    }

    private void UpdateStatCards(long scans, long duplicates, long spaceBytes, int watchedFolders)
    {
        QuickStats = new ObservableCollection<QuickStatItem>
        {
            new("Toplam Tarama", scans.ToString("N0"), "🔍", "#89B4FA"),
            new("Bulunan Kopya", duplicates.ToString("N0"), "📋", "#F38BA8"),
            new("Kazanılan Alan", ByteSizeFormatter.Format(spaceBytes), "💾", "#A6E3A1"),
            new("İzlenen Klasör", watchedFolders.ToString("N0"), "👁️", "#F9E2AF")
        };
    }

    [RelayCommand]
    private void StartQuickScan()
    {
        _navigationService.NavigateTo("scan-setup");
    }

    [RelayCommand]
    private void StartImageScan()
    {
        _navigationService.NavigateTo("image-compare");
    }

    [RelayCommand]
    private void StartAudioScan()
    {
        _navigationService.NavigateTo("audio-compare");
    }

    [RelayCommand]
    private void OpenSettings()
    {
        _navigationService.NavigateTo("settings");
    }
}

/// <summary>
/// Represents a quick stat card on the dashboard.
/// </summary>
public record QuickStatItem(string Title, string Value, string Icon, string Color);

/// <summary>
/// Represents a recent scan entry.
/// </summary>
public record RecentScanItem(
    string ProfileName, 
    DateTime ScanDate, 
    int DuplicatesFound, 
    long SpaceSaveable, 
    string Status);
