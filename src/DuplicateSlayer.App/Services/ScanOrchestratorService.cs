using System.Collections.ObjectModel;
using System.Diagnostics;
using DuplicateSlayer.Comparison.Audio;
using DuplicateSlayer.Comparison.Document;
using DuplicateSlayer.Comparison.Hashing;
using DuplicateSlayer.Comparison.Image;
using DuplicateSlayer.Comparison.Video;
using DuplicateSlayer.Core.Enums;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Core.Models;
using Serilog;

namespace DuplicateSlayer.App.Services;

/// <summary>
/// Orchestrates the entire scanning and comparison lifecycle.
/// </summary>
public class ScanOrchestratorService
{
    private readonly IFileScanner _fileScanner;
    private readonly IScanHistoryService? _historyService;

    public ScanOrchestratorService(
        IFileScanner fileScanner,
        IScanHistoryService? historyService = null)
    {
        _fileScanner = fileScanner;
        _historyService = historyService;
    }

    /// <summary>
    /// Executes a complete scan and duplicate identification run for the given profile.
    /// </summary>
    public async Task<ScanResult> RunScanAsync(
        ScanProfile profile,
        IProgress<ScanProgress>? progress,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var stopwatch = Stopwatch.StartNew();
        var result = new ScanResult
        {
            Id = Guid.NewGuid(),
            ProfileId = profile.Id,
            StartTime = DateTime.UtcNow,
            State = ScanState.Scanning
        };

        try
        {
            Log.Information("Starting scan for profile '{ProfileName}' with mode {ScanMode}", profile.Name, profile.ScanMode);

            // Phase 1: File Discovery
            progress?.Report(new ScanProgress(
                CurrentFile: "Dosyalar aranıyor...",
                ProcessedFiles: 0,
                TotalFiles: 0,
                CurrentPhase: "📂 Dosya Keşfi",
                PercentComplete: 0,
                BytesProcessed: 0,
                TotalBytes: 0,
                EstimatedTimeRemaining: null));

            var scannedFiles = (await _fileScanner.ScanAsync(profile, progress, ct)).ToList();
            result.TotalFilesScanned = scannedFiles.Count;

            ct.ThrowIfCancellationRequested();

            if (scannedFiles.Count < 2)
            {
                result.EndTime = DateTime.UtcNow;
                result.State = ScanState.Completed;
                result.RecalculateTotals();
                return result;
            }

            // Phase 2: Duplicate Comparison based on mode
            IFileComparer comparer = profile.ScanMode switch
            {
                ScanMode.ImageOnly => new ImageCompareService(null, true),
                ScanMode.AudioOnly => new AudioCompareService(),
                ScanMode.VideoOnly => new VideoCompareService(),
                ScanMode.DocumentOnly => new DocumentCompareService(),
                _ => new HashComparerService()
            };

            result.State = ScanState.Comparing;
            var groups = await comparer.CompareAsync(scannedFiles, profile, progress, ct);

            result.Groups = new ObservableCollection<DuplicateGroup>(groups);
            result.RecalculateTotals();
            result.EndTime = DateTime.UtcNow;
            result.State = ScanState.Completed;

            stopwatch.Stop();
            Log.Information("Scan completed in {Elapsed}. Found {Duplicates} duplicates in {Groups} groups",
                stopwatch.Elapsed, result.TotalDuplicatesFound, result.Groups.Count);

            // Save to history repository if available
            if (_historyService != null)
            {
                try
                {
                    await _historyService.SaveScanResultAsync(result);
                }
                catch (Exception ex)
                {
                    Log.Warning(ex, "Failed to persist scan result to history database");
                }
            }

            return result;
        }
        catch (OperationCanceledException)
        {
            result.EndTime = DateTime.UtcNow;
            result.State = ScanState.Cancelled;
            result.ErrorMessage = "Tarama kullanıcı tarafından iptal edildi.";
            Log.Information("Scan was cancelled by user");
            throw;
        }
        catch (Exception ex)
        {
            result.EndTime = DateTime.UtcNow;
            result.State = ScanState.Error;
            result.ErrorMessage = ex.Message;
            Log.Error(ex, "Unhandled error during scan execution");
            throw;
        }
    }
}
