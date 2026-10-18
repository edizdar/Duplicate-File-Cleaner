using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// ViewModel for displaying and managing scan results.
/// </summary>
public partial class ScanResultsViewModel : ObservableObject
{
    private readonly IFileHandler _fileHandler;
    private readonly ISelectionAssistant _selectionAssistant;

    [ObservableProperty]
    private ScanResult? _currentResult;

    [ObservableProperty]
    private ObservableCollection<DuplicateGroup> _duplicateGroups = new();

    [ObservableProperty]
    private DuplicateGroup? _selectedGroup;

    [ObservableProperty]
    private ScannedFile? _selectedFile;

    [ObservableProperty]
    private ScannedFile? _previewFile1;

    [ObservableProperty]
    private ScannedFile? _previewFile2;

    [ObservableProperty]
    private long _totalDuplicates;

    [ObservableProperty]
    private string _formattedDuplicateSize = "0 B";

    [ObservableProperty]
    private long _selectedCount;

    [ObservableProperty]
    private string _formattedSelectedSize = "0 B";

    [ObservableProperty]
    private string _searchFilter = "";

    [ObservableProperty]
    private string _sortBy = "Size";

    [ObservableProperty]
    private bool _isProcessing;

    [ObservableProperty]
    private string _statusMessage = "";

    public ScanResultsViewModel(IFileHandler fileHandler, ISelectionAssistant selectionAssistant)
    {
        _fileHandler = fileHandler;
        _selectionAssistant = selectionAssistant;
    }

    [RelayCommand]
    private void StartNewScan()
    {
        var nav = App.Services.GetService(typeof(NavigationService)) as NavigationService;
        nav?.NavigateTo("scan-setup");
    }

    [RelayCommand]
    private void OpenFile(ScannedFile? file)
    {
        if (file == null || !System.IO.File.Exists(file.FullPath)) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file.FullPath) { UseShellExecute = true });
        }
        catch { }
    }

    [RelayCommand]
    private void OpenContainingFolder(ScannedFile? file)
    {
        if (file == null || !System.IO.File.Exists(file.FullPath)) return;
        try
        {
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{file.FullPath}\"");
        }
        catch { }
    }

    public void LoadResults(ScanResult result)
    {
        CurrentResult = result;
        DuplicateGroups = result.Groups;
        TotalDuplicates = result.TotalDuplicatesFound;
        UpdateSelectedCount();
    }

    partial void OnSelectedGroupChanged(DuplicateGroup? value)
    {
        if (value is { Files.Count: >= 2 })
        {
            PreviewFile1 = value.Files[0];
            PreviewFile2 = value.Files[1];
        }
    }

    [RelayCommand]
    private void SelectAllDuplicates()
    {
        foreach (var group in DuplicateGroups)
        {
            bool isFirst = true;
            foreach (var file in group.Files)
            {
                file.IsSelected = !isFirst;
                isFirst = false;
            }
        }
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void DeselectAll()
    {
        foreach (var group in DuplicateGroups)
            foreach (var file in group.Files)
                file.IsSelected = false;
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void InvertSelection()
    {
        foreach (var group in DuplicateGroups)
            foreach (var file in group.Files)
                file.IsSelected = !file.IsSelected;
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void ApplySmartSelection()
    {
        var rules = _selectionAssistant.GetDefaultRules();
        _selectionAssistant.ApplyRules(DuplicateGroups, rules);
        UpdateSelectedCount();
    }

    [RelayCommand]
    private async Task DeleteSelectedAsync()
    {
        var selectedFiles = DuplicateGroups
            .SelectMany(g => g.Files)
            .Where(f => f.IsSelected)
            .ToList();

        if (selectedFiles.Count == 0)
        {
            StatusMessage = "⚠️ Hiç dosya seçilmedi!";
            return;
        }

        IsProcessing = true;
        StatusMessage = $"🗑️ {selectedFiles.Count} dosya siliniyor...";
        int deleted = 0;

        try
        {
            foreach (var file in selectedFiles)
            {
                await _fileHandler.ExecuteAsync(FileAction.RecycleBin, file, null, CancellationToken.None);
                deleted++;
                StatusMessage = $"🗑️ Siliniyor... {deleted}/{selectedFiles.Count}";
            }

            StatusMessage = $"✅ {deleted} dosya çöp kutusuna gönderildi!";
            // Remove deleted files from groups
            RemoveDeletedFiles(selectedFiles);
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Hata: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private async Task MoveSelectedAsync()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Taşınacak Klasörü Seçin"
        };

        if (dialog.ShowDialog() != true) return;

        var selectedFiles = DuplicateGroups
            .SelectMany(g => g.Files)
            .Where(f => f.IsSelected)
            .ToList();

        if (selectedFiles.Count == 0) return;

        IsProcessing = true;
        int moved = 0;

        try
        {
            foreach (var file in selectedFiles)
            {
                await _fileHandler.ExecuteAsync(FileAction.MoveToFolder, file, dialog.FolderName, CancellationToken.None);
                moved++;
                StatusMessage = $"📦 Taşınıyor... {moved}/{selectedFiles.Count}";
            }
            StatusMessage = $"✅ {moved} dosya taşındı!";
            RemoveDeletedFiles(selectedFiles);
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Hata: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private async Task CreateHardLinksAsync()
    {
        var selectedFiles = DuplicateGroups
            .SelectMany(g => g.Files)
            .Where(f => f.IsSelected)
            .ToList();

        if (selectedFiles.Count == 0) return;

        IsProcessing = true;
        int linked = 0;

        try
        {
            foreach (var file in selectedFiles)
            {
                var group = DuplicateGroups.FirstOrDefault(g => g.Files.Contains(file));
                var representative = group?.Representative ?? group?.Files.FirstOrDefault(f => !f.IsSelected);
                if (representative == null) continue;

                await _fileHandler.ExecuteAsync(FileAction.HardLink, file, representative.FullPath, CancellationToken.None);
                linked++;
                StatusMessage = $"🔗 Hard Link oluşturuluyor... {linked}/{selectedFiles.Count}";
            }
            StatusMessage = $"✅ {linked} hard link oluşturuldu!";
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Hata: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private void ExportReport()
    {
        // TODO: Open report dialog
        StatusMessage = "📊 Rapor dışa aktarılıyor...";
    }

    private void RemoveDeletedFiles(List<ScannedFile> deletedFiles)
    {
        foreach (var file in deletedFiles)
        {
            var group = DuplicateGroups.FirstOrDefault(g => g.Files.Contains(file));
            group?.Files.Remove(file);
        }

        // Remove empty or single-file groups
        var emptyGroups = DuplicateGroups.Where(g => g.Files.Count < 2).ToList();
        foreach (var g in emptyGroups)
            DuplicateGroups.Remove(g);

        UpdateSelectedCount();
    }

    private void UpdateSelectedCount()
    {
        var selected = DuplicateGroups
            .SelectMany(g => g.Files)
            .Where(f => f.IsSelected)
            .ToList();

        SelectedCount = selected.Count;
        var totalSize = selected.Sum(f => f.FileSize);
        FormattedSelectedSize = FormatSize(totalSize);
    }

    private static string FormatSize(long bytes) => bytes switch
    {
        < 1024 => $"{bytes} B",
        < 1024 * 1024 => $"{bytes / 1024.0:F1} KB",
        < 1024 * 1024 * 1024 => $"{bytes / (1024.0 * 1024):F1} MB",
        _ => $"{bytes / (1024.0 * 1024 * 1024):F2} GB"
    };
}
