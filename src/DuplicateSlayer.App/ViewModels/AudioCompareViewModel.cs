using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// Dedicated ViewModel for music and audio duplicate identification via tags and duration.
/// </summary>
public partial class AudioCompareViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;
    private readonly ScanOrchestratorService _scanOrchestrator;
    private readonly ScanResultsViewModel _scanResultsViewModel;

    [ObservableProperty]
    private ObservableCollection<string> _searchPaths = new();

    [ObservableProperty]
    private bool _compareTitle = true;

    [ObservableProperty]
    private bool _compareArtist = true;

    [ObservableProperty]
    private bool _compareAlbum = true;

    [ObservableProperty]
    private bool _compareDuration = true;

    [ObservableProperty]
    private int _durationToleranceSeconds = 3;

    [ObservableProperty]
    private double _similarityThreshold = 85;

    [ObservableProperty]
    private bool _autoSelectLowerBitrate = true;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private double _scanProgress;

    [ObservableProperty]
    private string _currentStatus = "Hazır";

    public AudioCompareViewModel(
        NavigationService navigationService,
        ScanOrchestratorService scanOrchestrator,
        ScanResultsViewModel scanResultsViewModel)
    {
        _navigationService = navigationService;
        _scanOrchestrator = scanOrchestrator;
        _scanResultsViewModel = scanResultsViewModel;

        var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        if (Directory.Exists(music))
            SearchPaths.Add(music);
    }

    [RelayCommand]
    private void AddFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Müzik Klasörü Seçin"
        };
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
    private async Task StartAudioScanAsync()
    {
        if (SearchPaths.Count == 0)
        {
            CurrentStatus = "⚠️ Lütfen en az bir müzik klasörü ekleyin!";
            return;
        }

        IsScanning = true;
        CurrentStatus = "Müzikler taranıyor ve etiketler karşılaştırılıyor...";
        ScanProgress = 0;
        _cts = new CancellationTokenSource();

        try
        {
            var profile = new ScanProfile
            {
                Name = $"Müzik Taraması - {DateTime.Now:HH:mm}",
                ScanMode = ScanMode.AudioOnly,
                AudioSimilarityThreshold = SimilarityThreshold,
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
    private void CancelScan()
    {
        _cts?.Cancel();
    }
}
