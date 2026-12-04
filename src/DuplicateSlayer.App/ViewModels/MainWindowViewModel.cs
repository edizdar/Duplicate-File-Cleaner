using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// ViewModel for the main application window.
/// </summary>
public partial class MainWindowViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;
    private readonly IScanHistoryService? _historyService;

    [ObservableProperty]
    private string _applicationTitle = "Duplicate File Cleaner (Yinelenen Dosya Temizleyici)";

    [ObservableProperty]
    private string _statusMessage = "Hazır";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private double _overallProgress;

    [ObservableProperty]
    private string _currentPageTitle = "Ana Sayfa";

    [ObservableProperty]
    private bool _isHelpOpen;

    [ObservableProperty]
    private bool _isHistoryOpen;

    [ObservableProperty]
    private ObservableCollection<ScanResult> _scanHistory = new();

    public NavigationService Navigation => _navigationService;

    public MainWindowViewModel(
        NavigationService navigationService,
        IScanHistoryService? historyService = null)
    {
        _navigationService = navigationService;
        _historyService = historyService;
        _navigationService.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(NavigationService.CurrentPageTitle))
                CurrentPageTitle = _navigationService.CurrentPageTitle;
        };
    }

    [RelayCommand]
    private void NavigateTo(string pageKey)
    {
        IsHelpOpen = false;
        IsHistoryOpen = false;
        _navigationService.NavigateTo(pageKey);
    }

    [RelayCommand]
    private void ShowHelp()
    {
        IsHistoryOpen = false;
        IsHelpOpen = true;
    }

    [RelayCommand]
    private void CloseHelp()
    {
        IsHelpOpen = false;
    }

    [RelayCommand]
    private async Task ShowScanHistoryAsync()
    {
        IsHelpOpen = false;
        ScanHistory.Clear();

        if (_historyService != null)
        {
            try
            {
                var items = await _historyService.GetHistoryAsync(25);
                foreach (var item in items)
                {
                    ScanHistory.Add(item);
                }
            }
            catch
            {
                // Ignore transient DB errors
            }
        }

        IsHistoryOpen = true;
    }

    [RelayCommand]
    private void CloseHistory()
    {
        IsHistoryOpen = false;
    }

    [RelayCommand]
    private void OpenUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return;
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }
}
