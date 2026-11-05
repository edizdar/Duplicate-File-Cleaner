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

    [ObservableProperty]
    private string _selectedViewMode = "Grid"; // "Grid", "List", "SideBySide"

    [ObservableProperty]
    private string _filterCategory = "All"; // "All", "Images", "Videos", "Audio", "Documents"

    [ObservableProperty]
    private double _thumbnailSize = 180;

    [ObservableProperty]
    private ScannedFile? _fullPreviewFile;

    [ObservableProperty]
    private bool _isFullPreviewOpen;

    [ObservableProperty]
    private ObservableCollection<DuplicateGroup> _displayGroups = new();

    [ObservableProperty]
    private int _imageGroupCount;

    [ObservableProperty]
    private int _videoGroupCount;

    [ObservableProperty]
    private int _audioGroupCount;

    [ObservableProperty]
    private int _documentGroupCount;

    public ScanResultsViewModel(IFileHandler fileHandler, ISelectionAssistant selectionAssistant)
    {
        _fileHandler = fileHandler;
        _selectionAssistant = selectionAssistant;
    }

    [RelayCommand]
    private void SwitchViewMode(string mode)
    {
        SelectedViewMode = mode;
    }

    [RelayCommand]
    private void SetFilterCategory(string category)
    {
        FilterCategory = category;
        UpdateDisplayGroups();
    }

    [RelayCommand]
    private void ShowFullPreview(ScannedFile? file)
    {
        if (file == null) return;
        FullPreviewFile = file;
        IsFullPreviewOpen = true;
    }

    [RelayCommand]
    private void CloseFullPreview()
    {
        IsFullPreviewOpen = false;
        FullPreviewFile = null;
    }

    [RelayCommand]
    private void ToggleFileSelection(ScannedFile? file)
    {
        if (file == null) return;
        file.IsSelected = !file.IsSelected;
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void KeepFirstInGroup(DuplicateGroup? group)
    {
        if (group == null) return;
        bool isFirst = true;
        foreach (var file in group.Files)
        {
            file.IsSelected = !isFirst;
            isFirst = false;
        }
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void KeepHighestResInGroup(DuplicateGroup? group)
    {
        if (group == null || group.Files.Count == 0) return;
        var best = group.Files
            .OrderByDescending(f => (f.ImageWidth ?? 0) * (f.ImageHeight ?? 0))
            .ThenByDescending(f => f.AudioBitrate ?? 0)
            .ThenByDescending(f => f.FileSize)
            .FirstOrDefault();

        foreach (var file in group.Files)
        {
            file.IsSelected = (file != best);
        }
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void KeepNewestInGroup(DuplicateGroup? group)
    {
        if (group == null || group.Files.Count == 0) return;
        var newest = group.Files.OrderByDescending(f => f.ModifiedDate).FirstOrDefault();
        foreach (var file in group.Files)
        {
            file.IsSelected = (file != newest);
        }
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void KeepOldestInGroup(DuplicateGroup? group)
    {
        if (group == null || group.Files.Count == 0) return;
        var oldest = group.Files.OrderBy(f => f.ModifiedDate).FirstOrDefault();
        foreach (var file in group.Files)
        {
            file.IsSelected = (file != oldest);
        }
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void SelectAllInGroup(DuplicateGroup? group)
    {
        if (group == null) return;
        foreach (var file in group.Files) file.IsSelected = true;
        UpdateSelectedCount();
    }

    [RelayCommand]
    private void DeselectAllInGroup(DuplicateGroup? group)
    {
        if (group == null) return;
        foreach (var file in group.Files) file.IsSelected = false;
        UpdateSelectedCount();
    }

    // ==========================================
    // GLOBAL TOPLU SEÇİM ASİSTANI (BATCH SELECTION)
    // ==========================================

    [RelayCommand]
    public void SelectKeepFirstAll()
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
        StatusMessage = $"⚡ Her grupta 1 orijinal korundu, {SelectedCount} kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepHighestQualityAll()
    {
        foreach (var group in DuplicateGroups)
        {
            if (group.Files.Count == 0) continue;
            var best = group.Files
                .OrderByDescending(f => (f.ImageWidth ?? 0) * (f.ImageHeight ?? 0))
                .ThenByDescending(f => f.AudioBitrate ?? 0)
                .ThenByDescending(f => f.FileSize)
                .FirstOrDefault();

            foreach (var file in group.Files)
            {
                file.IsSelected = (file != best);
            }
        }
        UpdateSelectedCount();
        StatusMessage = $"📐 En yüksek çözünürlüklü/kaliteli dosyalar korundu, {SelectedCount} kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepNewestAll()
    {
        foreach (var group in DuplicateGroups)
        {
            if (group.Files.Count == 0) continue;
            var newest = group.Files.OrderByDescending(f => f.ModifiedDate).FirstOrDefault();
            foreach (var file in group.Files)
            {
                file.IsSelected = (file != newest);
            }
        }
        UpdateSelectedCount();
        StatusMessage = $"🕒 En yeni dosyalar korundu, {SelectedCount} eski kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepOldestAll()
    {
        foreach (var group in DuplicateGroups)
        {
            if (group.Files.Count == 0) continue;
            var oldest = group.Files.OrderBy(f => f.ModifiedDate).FirstOrDefault();
            foreach (var file in group.Files)
            {
                file.IsSelected = (file != oldest);
            }
        }
        UpdateSelectedCount();
        StatusMessage = $"⏳ En eski (orijinal) dosyalar korundu, {SelectedCount} yeni kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepShortestNameAll()
    {
        foreach (var group in DuplicateGroups)
        {
            if (group.Files.Count == 0) continue;
            var shortest = group.Files.OrderBy(f => f.FileName.Length).FirstOrDefault();
            foreach (var file in group.Files)
            {
                file.IsSelected = (file != shortest);
            }
        }
        UpdateSelectedCount();
        StatusMessage = $"🏷️ En kısa isimli (orijinal) dosyalar korundu, {SelectedCount} kopya işaretlendi.";
    }

    [RelayCommand]
    public void SelectByFolderPrompt()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "İçindeki Kopyaların Silinmesi İstenen Klasörü Seçin"
        };

        if (dialog.ShowDialog() == true && !string.IsNullOrWhiteSpace(dialog.FolderName))
        {
            string targetFolder = dialog.FolderName;
            int marked = 0;
            foreach (var group in DuplicateGroups)
            {
                // Ensure we never select ALL files in a group
                var inFolder = group.Files.Where(f => f.FullPath.StartsWith(targetFolder, StringComparison.OrdinalIgnoreCase)).ToList();
                if (inFolder.Count < group.Files.Count)
                {
                    foreach (var file in inFolder)
                    {
                        file.IsSelected = true;
                        marked++;
                    }
                }
                else if (inFolder.Count == group.Files.Count && group.Files.Count > 1)
                {
                    // If all files in group are in this folder, keep the first one
                    for (int i = 0; i < group.Files.Count; i++)
                    {
                        group.Files[i].IsSelected = (i > 0);
                        if (i > 0) marked++;
                    }
                }
            }
            UpdateSelectedCount();
            StatusMessage = $"📁 '{Path.GetFileName(targetFolder)}' klasöründeki {marked} kopya dosya işaretlendi.";
        }
    }

    [RelayCommand]
    public void SelectAllFiles()
    {
        foreach (var group in DuplicateGroups)
            foreach (var file in group.Files)
                file.IsSelected = true;
        UpdateSelectedCount();
        StatusMessage = $"⚠️ Tüm dosyalar ({SelectedCount}) işaretlendi.";
    }

    [RelayCommand]
    public void DeselectAll()
    {
        foreach (var group in DuplicateGroups)
            foreach (var file in group.Files)
                file.IsSelected = false;
        UpdateSelectedCount();
        StatusMessage = "Tüm seçimler kaldırıldı.";
    }

    [RelayCommand]
    public void InvertSelection()
    {
        foreach (var group in DuplicateGroups)
            foreach (var file in group.Files)
                file.IsSelected = !file.IsSelected;
        UpdateSelectedCount();
        StatusMessage = $"Seçimler tersine çevrildi ({SelectedCount} dosya seçili).";
    }

    [RelayCommand]
    public void ApplySmartSelection()
    {
        var rules = _selectionAssistant.GetDefaultRules();
        _selectionAssistant.ApplyRules(DuplicateGroups, rules);
        UpdateSelectedCount();
        StatusMessage = $"🧠 Akıllı seçim uygulandı ({SelectedCount} dosya silinmeye işaretlendi).";
    }

    partial void OnSearchFilterChanged(string value) => UpdateDisplayGroups();

    public void UpdateDisplayGroups()
    {
        var query = DuplicateGroups.AsEnumerable();

        if (FilterCategory == "Images")
        {
            query = query.Where(g => g.Files.Any(f => ThumbnailService.IsImageFile(f.FullPath)));
        }
        else if (FilterCategory == "Videos")
        {
            query = query.Where(g => g.Files.Any(f => ThumbnailService.IsVideoFile(f.FullPath)));
        }
        else if (FilterCategory == "Audio")
        {
            var audioExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".wma", ".opus" };
            query = query.Where(g => g.Files.Any(f => audioExts.Contains(f.Extension)));
        }
        else if (FilterCategory == "Documents")
        {
            var docExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt" };
            query = query.Where(g => g.Files.Any(f => docExts.Contains(f.Extension)));
        }

        if (!string.IsNullOrWhiteSpace(SearchFilter))
        {
            query = query.Where(g => g.Files.Any(f =>
                f.FileName.Contains(SearchFilter, StringComparison.OrdinalIgnoreCase) ||
                f.DirectoryPath.Contains(SearchFilter, StringComparison.OrdinalIgnoreCase)));
        }

        DisplayGroups = new ObservableCollection<DuplicateGroup>(query);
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

        // Subscribe to live property changes on every file for instant counter updates
        foreach (var group in DuplicateGroups)
        {
            foreach (var file in group.Files)
            {
                file.PropertyChanged += (s, e) =>
                {
                    if (e.PropertyName == nameof(ScannedFile.IsSelected))
                    {
                        UpdateSelectedCount();
                    }
                };
            }
        }

        ImageGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => ThumbnailService.IsImageFile(f.FullPath)));
        VideoGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => ThumbnailService.IsVideoFile(f.FullPath)));
        var audioExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".wma", ".opus" };
        AudioGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => audioExts.Contains(f.Extension)));
        var docExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt" };
        DocumentGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => docExts.Contains(f.Extension)));

        // Automatically set optimal view mode
        if (ImageGroupCount > 0 || VideoGroupCount > 0)
        {
            SelectedViewMode = "Grid";
            // AUTOMATIC BATCH SELECTION: For videos & images, automatically preserve highest quality / resolution
            SelectKeepHighestQualityAll();
        }
        else
        {
            SelectedViewMode = "List";
            // AUTOMATIC BATCH SELECTION: For generic files, keep 1 original per group
            SelectKeepFirstAll();
        }

        UpdateDisplayGroups();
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

        UpdateDisplayGroups();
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
