using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// Dedicated ViewModel for video duplicate scanning.
/// </summary>
public partial class VideoCompareViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;
    private readonly ScanOrchestratorService _scanOrchestrator;
    private readonly ScanResultsViewModel _scanResultsViewModel;

    [ObservableProperty]
    private ObservableCollection<string> _searchPaths = new();

    [ObservableProperty]
    private bool _matchDuration = true;

    [ObservableProperty]
    private bool _matchResolution = true;

    [ObservableProperty]
    private int _durationToleranceSeconds = 2;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private double _scanProgress;

    [ObservableProperty]
    private string _currentStatus = "Hazır";

    public VideoCompareViewModel(
        NavigationService navigationService,
        ScanOrchestratorService scanOrchestrator,
        ScanResultsViewModel scanResultsViewModel)
    {
        _navigationService = navigationService;
        _scanOrchestrator = scanOrchestrator;
        _scanResultsViewModel = scanResultsViewModel;

        var videos = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
        if (Directory.Exists(videos))
            SearchPaths.Add(videos);
    }

    [RelayCommand]
    private void AddFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "Video Klasörü Seçin" };
        if (dialog.ShowDialog() == true && !SearchPaths.Contains(dialog.FolderName))
            SearchPaths.Add(dialog.FolderName);
    }

    [RelayCommand]
    private void RemoveFolder(string path)
    {
        SearchPaths.Remove(path);
    }

    private CancellationTokenSource? _cts;

    [RelayCommand]
    private async Task StartVideoScanAsync()
    {
        if (SearchPaths.Count == 0)
        {
            CurrentStatus = "⚠️ Lütfen en az bir video klasörü ekleyin!";
            return;
        }

        IsScanning = true;
        CurrentStatus = "Videolar taranıyor ve analiz ediliyor...";
        ScanProgress = 0;
        _cts = new CancellationTokenSource();

        try
        {
            var profile = new ScanProfile
            {
                Name = $"Video Taraması - {DateTime.Now:HH:mm}",
                ScanMode = ScanMode.VideoOnly,
                IncludeSubfolders = true
            };

            foreach (var p in SearchPaths)
                profile.SearchPaths.Add(p);

            var progress = new Progress<ScanProgress>(p =>
            {
                ScanProgress = p.PercentComplete;
                CurrentStatus = p.CurrentPhase;
            });

            var result = await _scanOrchestrator.RunScanAsync(profile, progress, _cts.Token);
            _scanResultsViewModel.LoadResults(result);
            _navigationService.NavigateTo("scan-results");
        }
        catch (OperationCanceledException)
        {
            CurrentStatus = "Tarama iptal edildi.";
        }
        catch (Exception ex)
        {
            CurrentStatus = $"Hata: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void CancelScan() => _cts?.Cancel();
}
