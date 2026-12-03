using System.Collections.ObjectModel;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Helpers;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// Represents a system storage drive for selection.
/// </summary>
public partial class DriveItem : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string RootPath { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string SpaceSummary { get; set; } = "";
    public double FreePercentage { get; set; }
}

/// <summary>
/// ViewModel for configuring and starting a scan.
/// </summary>
public partial class ScanSetupViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;
    private readonly ScanOrchestratorService _scanOrchestrator;
    private readonly ScanResultsViewModel _scanResultsViewModel;

    [ObservableProperty]
    private ObservableCollection<DriveItem> _systemDrives = new();

    [ObservableProperty]
    private ObservableCollection<string> _searchPaths = new();

    [ObservableProperty]
    private ObservableCollection<string> _excludePaths = new();

    [ObservableProperty]
    private ScanMode _selectedScanMode = ScanMode.Quick;

    [ObservableProperty]
    private HashAlgorithmType _selectedHashAlgorithm = HashAlgorithmType.XxHash3;

    [ObservableProperty]
    private bool _includeSubfolders = true;

    [ObservableProperty]
    private bool _includeHiddenFiles;

    [ObservableProperty]
    private bool _includeSystemFiles;

    [ObservableProperty]
    private bool _includeArchives;

    [ObservableProperty]
    private string _extensionFilter = "*.*";

    [ObservableProperty]
    private long _minFileSize;

    [ObservableProperty]
    private long _maxFileSize;

    [ObservableProperty]
    private double _imageSimilarityThreshold = 90;

    [ObservableProperty]
    private double _audioSimilarityThreshold = 85;

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private double _scanProgress;

    [ObservableProperty]
    private string _scanStatus = "Taranacak sürücü veya klasörleri seçip 'Taramayı Başlat'a tıklayın.";

    [ObservableProperty]
    private string _currentFile = "";

    [ObservableProperty]
    private long _filesProcessed;

    [ObservableProperty]
    private long _totalFiles;

    [ObservableProperty]
    private string _elapsedTime = "00:00:00";

    [ObservableProperty]
    private string _estimatedRemaining = "--:--:--";

    public Array ScanModes => Enum.GetValues(typeof(ScanMode));
    public Array HashAlgorithms => Enum.GetValues(typeof(HashAlgorithmType));

    public ScanSetupViewModel(
        NavigationService navigationService,
        ScanOrchestratorService scanOrchestrator,
        ScanResultsViewModel scanResultsViewModel)
    {
        _navigationService = navigationService;
        _scanOrchestrator = scanOrchestrator;
        _scanResultsViewModel = scanResultsViewModel;

        LoadSystemDrives();
    }

    private void LoadSystemDrives()
    {
        try
        {
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
            {
                var freeBytes = drive.AvailableFreeSpace;
                var totalBytes = drive.TotalSize;
                double freePct = totalBytes > 0 ? (double)freeBytes / totalBytes * 100.0 : 0;

                var item = new DriveItem
                {
                    RootPath = drive.RootDirectory.FullName,
                    DisplayName = $"{drive.Name} ({drive.VolumeLabel})",
                    SpaceSummary = $"{ByteSizeFormatter.Format(freeBytes)} boş / {ByteSizeFormatter.Format(totalBytes)}",
                    FreePercentage = freePct
                };

                item.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(DriveItem.IsSelected))
                    {
                        if (item.IsSelected && !SearchPaths.Contains(item.RootPath))
                            SearchPaths.Add(item.RootPath);
                        else if (!item.IsSelected && SearchPaths.Contains(item.RootPath))
                            SearchPaths.Remove(item.RootPath);
                    }
                };

                SystemDrives.Add(item);
            }
        }
        catch
        {
            // Fallback for restricted access
        }
    }

    [RelayCommand]
    private void AddPreset(string specialFolderKey)
    {
        string? path = specialFolderKey switch
        {
            "Downloads" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            "Documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "Desktop" => Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            "Pictures" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            "Music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
            "Videos" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
            _ => null
        };

        if (!string.IsNullOrEmpty(path) && Directory.Exists(path) &&
            !SearchPaths.Any(p => p.Equals(path, StringComparison.OrdinalIgnoreCase)))
        {
            SearchPaths.Add(path);
        }
    }

    [RelayCommand]
    private void AddSearchPath()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Taranacak Klasör Seçin",
            Multiselect = true
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (var folder in dialog.FolderNames)
            {
                if (!SearchPaths.Any(p => p.Equals(folder, StringComparison.OrdinalIgnoreCase)))
                    SearchPaths.Add(folder);
            }
        }
    }

    [RelayCommand]
    private void RemoveSearchPath(string path)
    {
        SearchPaths.Remove(path);
        var drive = SystemDrives.FirstOrDefault(d => d.RootPath.Equals(path, StringComparison.OrdinalIgnoreCase));
        if (drive != null) drive.IsSelected = false;
    }

    [RelayCommand]
    private void AddExcludePath()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Hariç Tutulacak Klasör Seçin"
        };

        if (dialog.ShowDialog() == true &&
            !ExcludePaths.Any(p => p.Equals(dialog.FolderName, StringComparison.OrdinalIgnoreCase)))
        {
            ExcludePaths.Add(dialog.FolderName);
        }
    }

    [RelayCommand]
    private void RemoveExcludePath(string path)
    {
        ExcludePaths.Remove(path);
    }

    private CancellationTokenSource? _scanCts;

    [RelayCommand]
    private async Task StartScanAsync()
    {
        if (SearchPaths.Count == 0)
        {
            ScanStatus = "⚠️ Lütfen en az bir sürücü veya klasör seçin!";
            return;
        }

        IsScanning = true;
        _scanCts = new CancellationTokenSource();
        ScanStatus = "Tarama başlatılıyor...";
        ScanProgress = 0;

        try
        {
            var profile = new ScanProfile
            {
                Name = $"Tarama {DateTime.Now:yyyy-MM-dd HH:mm}",
                ScanMode = SelectedScanMode,
                HashAlgorithm = SelectedHashAlgorithm,
                IncludeSubfolders = IncludeSubfolders,
                IncludeHiddenFiles = IncludeHiddenFiles,
                IncludeSystemFiles = IncludeSystemFiles,
                IncludeArchives = IncludeArchives,
                ImageSimilarityThreshold = ImageSimilarityThreshold,
                AudioSimilarityThreshold = AudioSimilarityThreshold
            };

            foreach (var path in SearchPaths)
                profile.SearchPaths.Add(path);
            foreach (var path in ExcludePaths)
                profile.ExcludePaths.Add(path);

            if (MinFileSize > 0) profile.MinFileSize = MinFileSize;
            if (MaxFileSize > 0) profile.MaxFileSize = MaxFileSize;

            if (!string.IsNullOrWhiteSpace(ExtensionFilter) &&
                !ExtensionFilter.Trim().Equals("*.*", StringComparison.Ordinal) &&
                !ExtensionFilter.Trim().Equals("*", StringComparison.Ordinal))
            {
                var exts = ExtensionFilter
                    .Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(e => e.StartsWith("*.", StringComparison.Ordinal) ? e[1..] : (e.StartsWith('.') ? e : "." + e))
                    .Distinct(StringComparer.OrdinalIgnoreCase);
                foreach (var ext in exts)
                {
                    profile.IncludeExtensions.Add(ext);
                }
            }

            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            ElapsedTime = "00:00:00";
            EstimatedRemaining = "--:--:--";

            var progress = new Progress<ScanProgress>(p =>
            {
                ScanProgress = p.PercentComplete;
                CurrentFile = p.CurrentFile;
                FilesProcessed = p.ProcessedFiles;
                TotalFiles = p.TotalFiles;
                ScanStatus = p.CurrentPhase;
                ElapsedTime = stopwatch.Elapsed.ToString(@"hh\:mm\:ss");
                if (p.EstimatedTimeRemaining.HasValue)
                    EstimatedRemaining = p.EstimatedTimeRemaining.Value.ToString(@"hh\:mm\:ss");
            });

            var result = await _scanOrchestrator.RunScanAsync(profile, progress, _scanCts.Token);

            // Pass result to ScanResultsViewModel and navigate
            _scanResultsViewModel.LoadResults(result);
            _navigationService.NavigateTo("scan-results");
        }
        catch (OperationCanceledException)
        {
            ScanStatus = "⛔ Tarama iptal edildi.";
        }
        catch (Exception ex)
        {
            ScanStatus = $"❌ Hata: {ex.Message}";
        }
        finally
        {
            IsScanning = false;
            _scanCts?.Dispose();
            _scanCts = null;
        }
    }

    [RelayCommand]
    private void CancelScan()
    {
        _scanCts?.Cancel();
        ScanStatus = "İptal ediliyor...";
    }
}
