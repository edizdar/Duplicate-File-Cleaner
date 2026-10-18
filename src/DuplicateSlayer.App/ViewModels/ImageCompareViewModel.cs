using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// Dedicated ViewModel for visual image duplicate and similarity scanning.
/// </summary>
public partial class ImageCompareViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;
    private readonly ScanOrchestratorService _scanOrchestrator;
    private readonly ScanResultsViewModel _scanResultsViewModel;

    [ObservableProperty]
    private ObservableCollection<string> _searchPaths = new();

    [ObservableProperty]
    private double _similarityThreshold = 90;

    [ObservableProperty]
    private bool _matchExifDate = true;

    [ObservableProperty]
    private bool _matchResolution;

    [ObservableProperty]
    private bool _useSsimHighAccuracy = true;

    [ObservableProperty]
    private bool _includeRotatedFlipped = true;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private double _scanProgress;

    [ObservableProperty]
    private string _currentStatus = "Hazır";

    [ObservableProperty]
    private string _currentFile = "";

    public ImageCompareViewModel(
        NavigationService navigationService,
        ScanOrchestratorService scanOrchestrator,
        ScanResultsViewModel scanResultsViewModel)
    {
        _navigationService = navigationService;
        _scanOrchestrator = scanOrchestrator;
        _scanResultsViewModel = scanResultsViewModel;

        // Default to user's Pictures folder
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        if (Directory.Exists(pictures))
        {
            SearchPaths.Add(pictures);
        }
    }

    [RelayCommand]
    private void AddFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Resim Klasörü Seçin"
        };
        if (dialog.ShowDialog() == true && !SearchPaths.Contains(dialog.FolderName))
        {
            SearchPaths.Add(dialog.FolderName);
        }
    }

    [RelayCommand]
    private void RemoveFolder(string path)
    {
        SearchPaths.Remove(path);
    }

    [RelayCommand]
    private void AddDownloadsFolder()
    {
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Directory.Exists(downloads) && !SearchPaths.Contains(downloads))
            SearchPaths.Add(downloads);
    }

    private CancellationTokenSource? _cts;

    [RelayCommand]
    private async Task StartImageScanAsync()
    {
        if (SearchPaths.Count == 0)
        {
            CurrentStatus = "⚠️ Lütfen en az bir resim klasörü ekleyin!";
            return;
        }

        IsScanning = true;
        CurrentStatus = "Resimler taranıyor ve görsel benzerlikler hesaplanıyor...";
        ScanProgress = 0;
        _cts = new CancellationTokenSource();

        try
        {
            var profile = new ScanProfile
            {
                Name = $"Resim Taraması - {DateTime.Now:HH:mm}",
                ScanMode = ScanMode.ImageOnly,
                ImageSimilarityThreshold = SimilarityThreshold,
                IncludeSubfolders = true
            };

            foreach (var p in SearchPaths)
                profile.SearchPaths.Add(p);

            var progress = new Progress<ScanProgress>(p =>
            {
                ScanProgress = p.PercentComplete;
                CurrentFile = p.CurrentFile;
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
