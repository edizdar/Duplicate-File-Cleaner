using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace DuplicateSlayer.Monitor;

/// <summary>
/// Implements <see cref="IFileWatcherService"/> providing real-time file monitoring across multiple directories,
/// debouncing file system events, and detecting duplicate files in batches as they are created.
/// </summary>
public sealed class FileWatcherService : IFileWatcherService
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly ConcurrentDictionary<string, DateTime> _debounceBuffer = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<long, List<string>> _sizeIndex = new();
    private readonly ConcurrentDictionary<string, string> _quickHashIndex = new(StringComparer.OrdinalIgnoreCase);

    private readonly TimeSpan _debounceInterval = TimeSpan.FromMilliseconds(500);
    private readonly object _stateLock = new();
    private CancellationTokenSource? _processingCts;
    private Task? _processingTask;
    private bool _isDisposed;

    /// <inheritdoc/>
    public bool IsWatching { get; private set; }

    /// <inheritdoc/>
    public IReadOnlyList<string> WatchedPaths
    {
        get
        {
            lock (_stateLock)
            {
                return _watchers.Select(static w => w.Path).Distinct().ToList();
            }
        }
    }

    /// <inheritdoc/>
    public event Action<string, string>? OnPotentialDuplicate;

    /// <inheritdoc/>
    public event EventHandler<PotentialDuplicateEventArgs>? PotentialDuplicateDetected;

    /// <summary>
    /// Starts watching the specified directories for file creations and changes.
    /// </summary>
    /// <param name="paths">List of directory paths to monitor.</param>
    public void StartWatching(List<string> paths)
    {
        StartWatching((IEnumerable<string>)paths);
    }

    /// <inheritdoc/>
    public void StartWatching(IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);

        lock (_stateLock)
        {
            StopWatching();

            _processingCts = new CancellationTokenSource();
            var ct = _processingCts.Token;

            foreach (var path in paths.Distinct())
            {
                if (!Directory.Exists(path))
                {
                    continue;
                }

                try
                {
                    var watcher = new FileSystemWatcher(path)
                    {
                        IncludeSubdirectories = true,
                        NotifyFilter = NotifyFilters.FileName |
                                       NotifyFilters.Size |
                                       NotifyFilters.LastWrite,
                        EnableRaisingEvents = true
                    };

                    watcher.Created += OnFileSystemEvent;
                    watcher.Changed += OnFileSystemEvent;
                    watcher.Renamed += OnFileSystemRenamed;

                    _watchers.Add(watcher);
                }
                catch
                {
                    // Ignore inaccessible root directories
                }
            }

            IsWatching = _watchers.Count > 0;
            if (IsWatching)
            {
                _processingTask = Task.Run(() => ProcessBufferLoopAsync(ct), ct);
            }
        }
    }

    /// <inheritdoc/>
    public void StopWatching()
    {
        lock (_stateLock)
        {
            if (!IsWatching && _watchers.Count == 0)
            {
                return;
            }

            _processingCts?.Cancel();
            _processingCts?.Dispose();
            _processingCts = null;

            foreach (var watcher in _watchers)
            {
                watcher.EnableRaisingEvents = false;
                watcher.Created -= OnFileSystemEvent;
                watcher.Changed -= OnFileSystemEvent;
                watcher.Renamed -= OnFileSystemRenamed;
                watcher.Dispose();
            }
            _watchers.Clear();
            _debounceBuffer.Clear();

            IsWatching = false;
        }
    }

    private void OnFileSystemEvent(object sender, FileSystemEventArgs e)
    {
        if (e.ChangeType is WatcherChangeTypes.Created or WatcherChangeTypes.Changed)
        {
            EnqueueFileChange(e.FullPath);
        }
    }

    private void OnFileSystemRenamed(object sender, RenamedEventArgs e)
    {
        EnqueueFileChange(e.FullPath);
    }

    private void EnqueueFileChange(string fullPath)
    {
        // Ignore directory events or temporary lock files
        string ext = Path.GetExtension(fullPath);
        if (string.Equals(ext, ".tmp", StringComparison.OrdinalIgnoreCase) ||
            Path.GetFileName(fullPath).StartsWith("~$", StringComparison.Ordinal))
        {
            return;
        }

        _debounceBuffer[fullPath] = DateTime.UtcNow;
    }

    private async Task ProcessBufferLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(200, ct).ConfigureAwait(false);

                DateTime now = DateTime.UtcNow;
                var readyToProcess = new List<string>();

                foreach (var (filePath, timestamp) in _debounceBuffer)
                {
                    if (now - timestamp >= _debounceInterval)
                    {
                        if (_debounceBuffer.TryRemove(filePath, out _))
                        {
                            readyToProcess.Add(filePath);
                        }
                    }
                }

                if (readyToProcess.Count > 0)
                {
                    await ProcessBatchAsync(readyToProcess, ct).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Continue loop on transient error
            }
        }
    }

    private async Task ProcessBatchAsync(IReadOnlyList<string> filePaths, CancellationToken ct)
    {
        foreach (var filePath in filePaths)
        {
            ct.ThrowIfCancellationRequested();

            if (!File.Exists(filePath))
            {
                continue;
            }

            // Wait briefly for file writer/copier to finish release
            long fileSize = await WaitForFileReadyAndGetSizeAsync(filePath, ct).ConfigureAwait(false);
            if (fileSize <= 0)
            {
                continue;
            }

            // Check if another known file has the same size
            string? matchedExisting = null;

            if (_sizeIndex.TryGetValue(fileSize, out var existingWithSameSize))
            {
                lock (existingWithSameSize)
                {
                    foreach (var candidate in existingWithSameSize)
                    {
                        if (string.Equals(candidate, filePath, StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (!File.Exists(candidate))
                        {
                            continue;
                        }

                        // Compute or retrieve quick hash for candidate
                        string? candidateHash = GetOrComputeQuickHash(candidate);
                        string? newFileHash = GetOrComputeQuickHash(filePath);

                        if (!string.IsNullOrEmpty(candidateHash) &&
                            !string.IsNullOrEmpty(newFileHash) &&
                            string.Equals(candidateHash, newFileHash, StringComparison.OrdinalIgnoreCase))
                        {
                            matchedExisting = candidate;
                            break;
                        }
                    }
                }
            }

            // Register this file into the index
            _sizeIndex.AddOrUpdate(
                fileSize,
                _ => [filePath],
                (_, list) =>
                {
                    lock (list)
                    {
                        if (!list.Contains(filePath, StringComparer.OrdinalIgnoreCase))
                        {
                            list.Add(filePath);
                        }
                    }
                    return list;
                });

            if (matchedExisting != null)
            {
                OnPotentialDuplicate?.Invoke(filePath, matchedExisting);
                PotentialDuplicateDetected?.Invoke(this, new PotentialDuplicateEventArgs(filePath, matchedExisting, fileSize));
            }
        }
    }

    private static async Task<long> WaitForFileReadyAndGetSizeAsync(string filePath, CancellationToken ct)
    {
        for (int i = 0; i < 5; i++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                return fs.Length;
            }
            catch (IOException)
            {
                await Task.Delay(200, ct).ConfigureAwait(false);
            }
            catch
            {
                return 0;
            }
        }

        return 0;
    }

    private string? GetOrComputeQuickHash(string filePath)
    {
        if (_quickHashIndex.TryGetValue(filePath, out var cached))
        {
            return cached;
        }

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            byte[] buffer = new byte[64 * 1024]; // First 64 KB
            int read = fs.Read(buffer, 0, buffer.Length);
            if (read <= 0)
            {
                return null;
            }

            byte[] hashBytes = SHA256.HashData(buffer.AsSpan(0, read));
            string hashStr = Convert.ToHexString(hashBytes);
            _quickHashIndex[filePath] = hashStr;
            return hashStr;
        }
        catch
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        StopWatching();
    }
}
