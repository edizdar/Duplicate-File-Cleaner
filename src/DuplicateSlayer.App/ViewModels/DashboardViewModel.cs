using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.App.Services;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// Dashboard ViewModel showing overview statistics and recent scans.
/// </summary>
public partial class DashboardViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;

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

    public DashboardViewModel(NavigationService navigationService)
    {
        _navigationService = navigationService;
        LoadDashboardData();
    }

    private void LoadDashboardData()
    {
        // Initialize with demo/default data
        QuickStats = new ObservableCollection<QuickStatItem>
        {
            new("Toplam Tarama", "0", "🔍", "#89B4FA"),
            new("Bulunan Kopya", "0", "📋", "#F38BA8"),
            new("Kazanılan Alan", "0 B", "💾", "#A6E3A1"),
            new("İzlenen Klasör", "0", "👁️", "#F9E2AF")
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
