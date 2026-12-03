using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;
using DuplicateSlayer.FileOps;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// ViewModel for displaying and managing scan results.
/// </summary>
public partial class ScanResultsViewModel : ObservableObject
{
    private readonly IFileHandler _fileHandler;
    private readonly ISelectionAssistant _selectionAssistant;
    private readonly IReportGenerator _reportGenerator;
    private readonly IUndoService _undoService;
    private readonly HashSet<string> _affectedDirectories = new(StringComparer.OrdinalIgnoreCase);
    private bool _isBatchUpdating;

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

    public ScanResultsViewModel(
        IFileHandler fileHandler,
        ISelectionAssistant selectionAssistant,
        IReportGenerator reportGenerator,
        IUndoService undoService)
    {
        _fileHandler = fileHandler;
        _selectionAssistant = selectionAssistant;
        _reportGenerator = reportGenerator;
        _undoService = undoService;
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
        RunBatchSelection(() =>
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
        });
        StatusMessage = $"⚡ Her grupta 1 orijinal korundu, {SelectedCount} kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepHighestQualityAll()
    {
        RunBatchSelection(() =>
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
        });
        StatusMessage = $"📐 En yüksek çözünürlüklü/kaliteli dosyalar korundu, {SelectedCount} kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepNewestAll()
    {
        RunBatchSelection(() =>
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
        });
        StatusMessage = $"🕒 En yeni dosyalar korundu, {SelectedCount} eski kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepOldestAll()
    {
        RunBatchSelection(() =>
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
        });
        StatusMessage = $"⏳ En eski (orijinal) dosyalar korundu, {SelectedCount} yeni kopya silinmek üzere işaretlendi.";
    }

    [RelayCommand]
    public void SelectKeepShortestNameAll()
    {
        RunBatchSelection(() =>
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
        });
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
            string normalizedPrefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(targetFolder)) + Path.DirectorySeparatorChar;
            int marked = 0;
            RunBatchSelection(() =>
            {
                foreach (var group in DuplicateGroups)
                {
                    // Ensure we never select ALL files in a group
                    var inFolder = group.Files.Where(f =>
                        Path.GetFullPath(f.FullPath).StartsWith(normalizedPrefix, StringComparison.OrdinalIgnoreCase)).ToList();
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
            });
            StatusMessage = $"📁 '{Path.GetFileName(Path.TrimEndingDirectorySeparator(targetFolder))}' klasöründeki {marked} kopya dosya işaretlendi.";
        }
    }

    [RelayCommand]
    public void SelectAllFiles()
    {
        RunBatchSelection(() =>
        {
            foreach (var group in DuplicateGroups)
                foreach (var file in group.Files)
                    file.IsSelected = true;
        });
        StatusMessage = $"⚠️ Tüm dosyalar ({SelectedCount}) işaretlendi.";
    }

    [RelayCommand]
    public void DeselectAll()
    {
        RunBatchSelection(() =>
        {
            foreach (var group in DuplicateGroups)
                foreach (var file in group.Files)
                    file.IsSelected = false;
        });
        StatusMessage = "Tüm seçimler kaldırıldı.";
    }

    [RelayCommand]
    public void InvertSelection()
    {
        RunBatchSelection(() =>
        {
            foreach (var group in DuplicateGroups)
                foreach (var file in group.Files)
                    file.IsSelected = !file.IsSelected;
        });
        StatusMessage = $"Seçimler tersine çevrildi ({SelectedCount} dosya seçili).";
    }

    [RelayCommand]
    public void ApplySmartSelection()
    {
        RunBatchSelection(() =>
        {
            var rules = _selectionAssistant.GetDefaultRules();
            _selectionAssistant.ApplyRules(DuplicateGroups, rules);
        });
        StatusMessage = $"🧠 Akıllı seçim uygulandı ({SelectedCount} dosya silinmeye işaretlendi).";
    }

    private void RunBatchSelection(Action action)
    {
        _isBatchUpdating = true;
        try
        {
            action();
        }
        finally
        {
            _isBatchUpdating = false;
            UpdateSelectedCount();
        }
    }

    partial void OnSearchFilterChanged(string value) => UpdateDisplayGroups();
    partial void OnSortByChanged(string value) => UpdateDisplayGroups();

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

        query = SortBy switch
        {
            "Count" => query.OrderByDescending(g => g.Files.Count),
            "Name" => query.OrderBy(g => g.Files.FirstOrDefault()?.FileName ?? string.Empty, StringComparer.OrdinalIgnoreCase),
            "Similarity" => query.OrderByDescending(g => g.SimilarityScore),
            _ => query.OrderByDescending(g => g.Files.Count > 1 ? g.Files.Sum(f => f.FileSize) - g.Files[0].FileSize : 0L)
        };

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
        ThumbnailService.ClearCache();
        CurrentResult = result;
        DuplicateGroups = result.Groups;

        // Subscribe to live property changes on every file for instant counter updates
        foreach (var group in DuplicateGroups)
        {
            foreach (var file in group.Files)
            {
                file.PropertyChanged += (s, e) =>
                {
                    if (!_isBatchUpdating && e.PropertyName == nameof(ScannedFile.IsSelected))
                    {
                        UpdateSelectedCount();
                    }
                };
            }
        }

        UpdateGroupStatistics();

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

        // Duplicate Cleaner 5-style Safety Guard: warn if all files in any group are selected
        int fullySelectedGroups = DuplicateGroups.Count(g => g.Files.Count > 0 && g.Files.All(f => f.IsSelected));
        if (fullySelectedGroups > 0)
        {
            var confirm = MessageBox.Show(
                $"⚠️ DİKKAT: {fullySelectedGroups} gruptaki TÜM kopyalar silinmek üzere işaretlenmiş!\n\n" +
                "Devam ederseniz bu dosyaların hiçbir kopyası kalmayacak.\n" +
                "Yine de çöp kutusuna göndermek istiyor musunuz?",
                "Tüm Kopyalar Seçili — Güvenlik Uyarısı",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
            {
                StatusMessage = "🛡️ Güvenlik uyarısı nedeniyle silme işlemi iptal edildi.";
                return;
            }
        }

        IsProcessing = true;
        StatusMessage = $"🗑️ {selectedFiles.Count} dosya siliniyor...";
        var deletedFiles = new List<ScannedFile>();

        try
        {
            foreach (var file in selectedFiles)
            {
                await _fileHandler.ExecuteAsync(FileAction.RecycleBin, file, null, CancellationToken.None);
                deletedFiles.Add(file);
                if (!string.IsNullOrEmpty(file.DirectoryPath))
                    _affectedDirectories.Add(file.DirectoryPath);
                StatusMessage = $"🗑️ Siliniyor... {deletedFiles.Count}/{selectedFiles.Count}";
            }

            StatusMessage = $"✅ {deletedFiles.Count} dosya çöp kutusuna gönderildi!";
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Hata ({deletedFiles.Count}/{selectedFiles.Count} silindi): {ex.Message}";
        }
        finally
        {
            if (deletedFiles.Count > 0)
            {
                RemoveDeletedFiles(deletedFiles);
            }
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
        var movedFiles = new List<ScannedFile>();

        try
        {
            foreach (var file in selectedFiles)
            {
                await _fileHandler.ExecuteAsync(FileAction.MoveToFolder, file, dialog.FolderName, CancellationToken.None);
                movedFiles.Add(file);
                if (!string.IsNullOrEmpty(file.DirectoryPath))
                    _affectedDirectories.Add(file.DirectoryPath);
                StatusMessage = $"📦 Taşınıyor... {movedFiles.Count}/{selectedFiles.Count}";
            }
            StatusMessage = $"✅ {movedFiles.Count} dosya taşındı!";
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Hata ({movedFiles.Count}/{selectedFiles.Count} taşındı): {ex.Message}";
        }
        finally
        {
            if (movedFiles.Count > 0)
            {
                RemoveDeletedFiles(movedFiles);
            }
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
                if (group == null) continue;

                var representative = group.Files.FirstOrDefault(f => !f.IsSelected && !ReferenceEquals(f, file))
                    ?? (group.Representative != null && !ReferenceEquals(group.Representative, file) ? group.Representative : null);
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
    private async Task ExportReportAsync()
    {
        if (CurrentResult == null || DuplicateGroups.Count == 0)
        {
            StatusMessage = "⚠️ Dışa aktarılacak tarama sonucu yok.";
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Tarama Raporunu Kaydet",
            FileName = $"DuplicateFileCleaner_Rapor_{DateTime.Now:yyyyMMdd_HHmm}",
            Filter = "HTML Raporu (*.html)|*.html|CSV Tablosu (*.csv)|*.csv|JSON Verisi (*.json)|*.json",
            DefaultExt = ".html"
        };

        if (dialog.ShowDialog() != true) return;

        IsProcessing = true;
        try
        {
            string ext = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            switch (ext)
            {
                case ".csv":
                    await _reportGenerator.GenerateCsvReportAsync(CurrentResult, dialog.FileName);
                    break;
                case ".json":
                    await _reportGenerator.GenerateJsonReportAsync(CurrentResult, dialog.FileName);
                    break;
                default:
                    await _reportGenerator.GenerateHtmlReportAsync(CurrentResult, dialog.FileName);
                    break;
            }

            StatusMessage = $"📊 Rapor kaydedildi: {Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Rapor hatası: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private async Task UndoLastActionAsync()
    {
        if (!_undoService.CanUndo)
        {
            StatusMessage = "ℹ️ Geri alınacak bir işlem bulunmuyor.";
            return;
        }

        IsProcessing = true;
        try
        {
            bool restored = await _undoService.UndoLastOperationAsync();
            StatusMessage = restored
                ? "↩️ Son dosya işlemi başarıyla geri alındı!"
                : "⚠️ Son işlem geri alınamadı (dosya çöp kutusundan manuel kurtarılabilir).";
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ Geri alma hatası: {ex.Message}";
        }
        finally
        {
            IsProcessing = false;
        }
    }

    [RelayCommand]
    private async Task CleanEmptyFoldersAsync()
    {
        if (_affectedDirectories.Count == 0)
        {
            StatusMessage = "ℹ️ Temizlenecek boş klasör tespit edilmedi.";
            return;
        }

        IsProcessing = true;
        try
        {
            int removed = await Task.Run(() =>
            {
                int count = 0;
                // Deepest directories first so parent folders can also become empty
                var dirs = _affectedDirectories
                    .OrderByDescending(d => d.Length)
                    .ToList();

                foreach (var dir in dirs)
                {
                    try
                    {
                        if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any())
                        {
                            Directory.Delete(dir, recursive: false);
                            count++;
                        }
                    }
                    catch
                    {
                        // Skip locked or protected directories
                    }
                }
                return count;
            });

            _affectedDirectories.Clear();
            StatusMessage = removed > 0
                ? $"🧹 {removed} adet boş klasör temizlendi!"
                : "ℹ️ Etkilenen klasörlerin hiçbiri boş değil.";
        }
        finally
        {
            IsProcessing = false;
        }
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

        UpdateGroupStatistics();
        UpdateDisplayGroups();
        UpdateSelectedCount();
    }

    private void UpdateGroupStatistics()
    {
        TotalDuplicates = DuplicateGroups.Sum(g => Math.Max(0, g.Files.Count - 1));
        long totalWastedBytes = DuplicateGroups.Sum(g =>
            g.Files.Count > 1 ? g.Files.Sum(f => f.FileSize) - g.Files[0].FileSize : 0L);
        FormattedDuplicateSize = FormatSize(totalWastedBytes);

        ImageGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => ThumbnailService.IsImageFile(f.FullPath)));
        VideoGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => ThumbnailService.IsVideoFile(f.FullPath)));
        var audioExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".ogg", ".wma", ".opus" };
        AudioGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => audioExts.Contains(f.Extension)));
        var docExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt" };
        DocumentGroupCount = DuplicateGroups.Count(g => g.Files.Any(f => docExts.Contains(f.Extension)));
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
