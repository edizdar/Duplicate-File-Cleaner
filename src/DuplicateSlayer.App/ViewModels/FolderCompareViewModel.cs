using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.IO;
using DuplicateSlayer.Comparison.Hashing;
using DuplicateSlayer.Core.Helpers;

namespace DuplicateSlayer.App.ViewModels;

public record FolderComparisonItem(
    string RelativePath,
    string Status, // "İki Klasörde de Var (Kopya)", "Yalnızca Klasör A'da Var", "Yalnızca Klasör B'de Var", "İçerik Farklı"
    string PathA,
    string PathB,
    string FormattedSize,
    string StatusColor);

/// <summary>
/// Dedicated ViewModel for comparing two folders against each other.
/// </summary>
public partial class FolderCompareViewModel : ObservableObject
{
    [ObservableProperty]
    private string _folderAPath = "";

    [ObservableProperty]
    private string _folderBPath = "";

    [ObservableProperty]
    private ObservableCollection<FolderComparisonItem> _comparisonResults = new();

    [ObservableProperty]
    private int _identicalCount;

    [ObservableProperty]
    private int _uniqueToACount;

    [ObservableProperty]
    private int _uniqueToBCount;

    [ObservableProperty]
    private int _differentContentCount;

    [ObservableProperty]
    private bool _isComparing;

    [ObservableProperty]
    private double _compareProgress;

    [ObservableProperty]
    private string _currentStatus = "Klasörleri seçip 'Karşılaştır' butonuna basın.";

    [RelayCommand]
    private void SelectFolderA()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "1. Klasörü (A) Seçin" };
        if (dialog.ShowDialog() == true) FolderAPath = dialog.FolderName;
    }

    [RelayCommand]
    private void SelectFolderB()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = "2. Klasörü (B) Seçin" };
        if (dialog.ShowDialog() == true) FolderBPath = dialog.FolderName;
    }

    private CancellationTokenSource? _cts;

    [RelayCommand]
    private async Task StartCompareAsync()
    {
        if (string.IsNullOrWhiteSpace(FolderAPath) || !Directory.Exists(FolderAPath))
        {
            CurrentStatus = "⚠️ Lütfen geçerli bir Klasör A seçin!";
            return;
        }

        if (string.IsNullOrWhiteSpace(FolderBPath) || !Directory.Exists(FolderBPath))
        {
            CurrentStatus = "⚠️ Lütfen geçerli bir Klasör B seçin!";
            return;
        }

        IsComparing = true;
        CurrentStatus = "Klasörler taranıyor ve dosya içerikleri karşılaştırılıyor...";
        CompareProgress = 0;
        ComparisonResults.Clear();
        _cts = new CancellationTokenSource();

        try
        {
            var results = await Task.Run(async () =>
            {
                var enumOptions = new EnumerationOptions
                {
                    IgnoreInaccessible = true,
                    RecurseSubdirectories = true
                };

                var filesA = Directory.EnumerateFiles(FolderAPath, "*", enumOptions)
                    .ToDictionary(f => Path.GetRelativePath(FolderAPath, f), StringComparer.OrdinalIgnoreCase);

                var filesB = Directory.EnumerateFiles(FolderBPath, "*", enumOptions)
                    .ToDictionary(f => Path.GetRelativePath(FolderBPath, f), StringComparer.OrdinalIgnoreCase);

                var allKeys = filesA.Keys.Union(filesB.Keys, StringComparer.OrdinalIgnoreCase).ToList();
                var items = new List<FolderComparisonItem>();
                int processed = 0;

                foreach (var relPath in allKeys)
                {
                    _cts.Token.ThrowIfCancellationRequested();

                    bool inA = filesA.TryGetValue(relPath, out var fullA);
                    bool inB = filesB.TryGetValue(relPath, out var fullB);

                    if (inA && inB)
                    {
                        var infoA = new FileInfo(fullA!);
                        var infoB = new FileInfo(fullB!);

                        if (infoA.Length == infoB.Length)
                        {
                            // Quick partial hash check
                            string hashA = await PartialHashProvider.ComputePartialHashAsync(fullA!, _cts.Token);
                            string hashB = await PartialHashProvider.ComputePartialHashAsync(fullB!, _cts.Token);

                            if (hashA == hashB)
                            {
                                items.Add(new FolderComparisonItem(
                                    relPath,
                                    "✅ Tam Eşleşen Kopya",
                                    fullA!, fullB!,
                                    ByteSizeFormatter.Format(infoA.Length),
                                    "#A6E3A1")); // Green
                            }
                            else
                            {
                                items.Add(new FolderComparisonItem(
                                    relPath,
                                    "⚠️ İçerik Farklı",
                                    fullA!, fullB!,
                                    ByteSizeFormatter.Format(infoA.Length),
                                    "#F9E2AF")); // Yellow
                            }
                        }
                        else
                        {
                            items.Add(new FolderComparisonItem(
                                relPath,
                                "⚠️ Boyut Farklı",
                                fullA!, fullB!,
                                $"{ByteSizeFormatter.Format(infoA.Length)} vs {ByteSizeFormatter.Format(infoB.Length)}",
                                "#F9E2AF"));
                        }
                    }
                    else if (inA)
                    {
                        var infoA = new FileInfo(fullA!);
                        items.Add(new FolderComparisonItem(
                            relPath,
                            "Yalnızca Klasör A'da Var",
                            fullA!, "-",
                            ByteSizeFormatter.Format(infoA.Length),
                            "#89B4FA")); // Blue
                    }
                    else
                    {
                        var infoB = new FileInfo(fullB!);
                        items.Add(new FolderComparisonItem(
                            relPath,
                            "Yalnızca Klasör B'de Var",
                            "-", fullB!,
                            ByteSizeFormatter.Format(infoB.Length),
                            "#CBA6F7")); // Mauve
                    }

                    processed++;
                    CompareProgress = (double)processed / allKeys.Count * 100.0;
                }

                return items;
            }, _cts.Token);

            ComparisonResults = new ObservableCollection<FolderComparisonItem>(results);
            IdenticalCount = results.Count(r => r.Status.Contains("Tam Eşleşen"));
            DifferentContentCount = results.Count(r => r.Status.Contains("Farklı"));
            UniqueToACount = results.Count(r => r.Status.Contains("Yalnızca Klasör A"));
            UniqueToBCount = results.Count(r => r.Status.Contains("Yalnızca Klasör B"));

            CurrentStatus = $"Karşılaştırma tamamlandı: {IdenticalCount} ortak kopya, {UniqueToACount} A'da benzersiz, {UniqueToBCount} B'de benzersiz.";
        }
        catch (OperationCanceledException)
        {
            CurrentStatus = "Karşılaştırma iptal edildi.";
        }
        catch (Exception ex)
        {
            CurrentStatus = $"Hata: {ex.Message}";
        }
        finally
        {
            IsComparing = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    private void CancelCompare() => _cts?.Cancel();
}
