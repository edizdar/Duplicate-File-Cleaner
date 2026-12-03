# 🏗️ Architecture & Developer Guide

This document describes the modular Clean Architecture of **Duplicate File Cleaner (Yinelenen Dosya Temizleyici)** (`DuplicateSlayer.slnx`) and how to extend, test, and contribute to the codebase.

---

## 1. High-Level Architecture

```mermaid
flowchart TD
    App["DuplicateSlayer.App\n(WPF-UI Fluent, MVVM, DI)"] --> Core["DuplicateSlayer.Core\n(Models, Enums, Interfaces)"]
    App --> Scanning["DuplicateSlayer.Scanning\n(FileScanner, ArchiveScanner, CloudScanner)"]
    App --> Comparison["DuplicateSlayer.Comparison\n(Hash, Image, Audio, Video, Document)"]
    App --> FileOps["DuplicateSlayer.FileOps\n(FileAction, Undo, HardLink, Report, Selection)"]
    App --> Monitor["DuplicateSlayer.Monitor\n(FileWatcher, AutoAction, Notifications)"]
    App --> Scheduler["DuplicateSlayer.Scheduler\n(Scheduled Scans)"]
    App --> Storage["DuplicateSlayer.Storage\n(SQLite Repositories & Hash Cache)"]

    Scanning --> Core
    Comparison --> Core
    FileOps --> Core
    Monitor --> Core
    Scheduler --> Core
    Storage --> Core
```

---

## 2. Multi-Stage Duplicate Detection Pipeline

To avoid reading gigabytes of unique files unnecessarily, exact duplicate detection in `HashComparerService` uses a 4-stage funnel:

```mermaid
flowchart LR
    A["Stage 1\nFile Size Grouping"] --> B["Stage 2\nPartial Hash\n(First 4KB + Last 4KB xxHash3)"]
    B --> C["Stage 3\nFull File Hash\n(xxHash3 / BLAKE3 / SHA-256)"]
    C --> D["Stage 4\nDuplicateGroup Formation"]
```

1. **Discovery & Deduplication (`FileScanner`):**
   - Recursively enumerates configured `SearchPaths` while respecting `ExcludePaths`, `IncludeExtensions`, `MinFileSize`, `MaxFileSize`, hidden/system flags.
   - Deduplicates discovered directories and files using case-insensitive `HashSet<string>` (`seenFiles`, `visitedDirs`) and skips `FileAttributes.ReparsePoint` to prevent symlink cycles and self-duplicates.
2. **Stage 1 (Size Grouping):** Files with unique sizes are immediately discarded.
3. **Stage 2 (Partial Hash):** Only size-colliding files read their first 4 KB + last 4 KB via `XxHashProvider.ComputePartialHashAsync`.
4. **Stage 3 (Full Hash):** Only files matching both size and partial hash compute full hashes in parallel (throttled via `SemaphoreSlim`).
5. **Media & Document Modes:**
   - `ImageCompareService`: Perceptual hashing (`PerceptualHasher`, `DifferenceHasher`) + `SsimCalculator`.
   - `AudioCompareService` & `TagCompareService`: Audio tag and metadata similarity.
   - `VideoCompareService`: Video metadata & frame/hash matching.
   - `DocumentCompareService`: `PdfTextExtractor` + `OfficeTextExtractor` text comparison.

---

## 3. Dependency Injection & Services

Configured in [App.xaml.cs](file:///D:/Projeler/Projeler/DuplicateSlayer/src/DuplicateSlayer.App/App.xaml.cs) using `Microsoft.Extensions.Hosting`:

- **Core Pipeline:** `IFileScanner`, `IFileComparer`, `ScanOrchestratorService`
- **File Operations:** `IHardLinkService`, `IUndoService`, `IReportGenerator`, `IFileHandler`, `ISelectionAssistant`
- **Persistence:** `AddDuplicateSlayerStorage()` (SQLite via `IAppDatabase`, `IScanHistoryService`, `ICacheService`, `ISettingsRepository`)
- **Background Automation:** `IFileWatcherService`, `INotificationService`, `IScanSchedulerService`

---

## 4. Non-Locking Media Thumbnails

`ThumbnailService` provides fast photo/video previews without locking files on disk:
- Images load with `BitmapCacheOption.OnLoad` and `Freeze()` for immediate handle release and cross-thread safety.
- Videos and fallback formats use Win32 `IShellItemImageFactory` with guaranteed `DeleteObject(hBitmap)` and `Marshal.ReleaseComObject(factory)` cleanup in `finally`.
- An upper-bounded cache (`MaxCacheEntries = 1000`) and `ClearCache()` on new scan results prevent unbounded memory growth.

---

## 5. Building & Testing

```powershell
# Build entire solution
dotnet build DuplicateSlayer.slnx

# Run xUnit test suite
dotnet test DuplicateSlayer.slnx --verbosity normal
```

### Contributing
1. Fork the repository and create a feature branch (`git checkout -b feat/my-feature`).
2. Follow nullable reference type safety and zero-warning builds.
3. Add xUnit tests in `tests/DuplicateSlayer.Tests` for new logic or bug fixes.
4. Open a Pull Request describing your changes.
