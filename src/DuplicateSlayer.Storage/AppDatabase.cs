using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SQLite;
using DuplicateSlayer.Storage.Entities;
using DuplicateSlayer.Storage.Interfaces;

namespace DuplicateSlayer.Storage;

/// <summary>
/// Manages SQLite database lifecycle, schema migrations, and connection provisioning.
/// Configured for high-throughput multi-threaded operations using Write-Ahead Logging (WAL).
/// </summary>
public sealed class AppDatabase : IAppDatabase, IAsyncDisposable, IDisposable
{
    private readonly ILogger<AppDatabase> _logger;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private bool _isInitialized;
    private bool _isDisposed;

    /// <summary>
    /// Gets the underlying SQLite asynchronous connection.
    /// </summary>
    public SQLiteAsyncConnection Connection { get; }

    /// <summary>
    /// Gets the absolute physical path to the database file on disk.
    /// </summary>
    public string DatabasePath { get; }

    /// <summary>
    /// Gets the recommended default database file path in the user's LocalAppData folder.
    /// (e.g. C:\Users\{User}\AppData\Local\DuplicateSlayer\DuplicateSlayer.db).
    /// </summary>
    public static string DefaultDatabasePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "DuplicateSlayer",
            "DuplicateSlayer.db");

    /// <summary>
    /// Initializes a new instance of the <see cref="AppDatabase"/> class.
    /// </summary>
    /// <param name="dbPath">Optional custom path to the SQLite file. If omitted, uses <see cref="DefaultDatabasePath"/>.</param>
    /// <param name="logger">Optional logger instance for database diagnostics.</param>
    public AppDatabase(string? dbPath = null, ILogger<AppDatabase>? logger = null)
    {
        _logger = logger ?? NullLogger<AppDatabase>.Instance;
        DatabasePath = string.IsNullOrWhiteSpace(dbPath) ? DefaultDatabasePath : Path.GetFullPath(dbPath);

        try
        {
            var directory = Path.GetDirectoryName(DatabasePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                _logger.LogInformation("Created database storage directory at {Directory}", directory);
            }

            var connectionString = new SQLiteConnectionString(
                DatabasePath,
                SQLiteOpenFlags.ReadWrite | SQLiteOpenFlags.Create | SQLiteOpenFlags.SharedCache | SQLiteOpenFlags.FullMutex,
                storeDateTimeAsTicks: true);

            Connection = new SQLiteAsyncConnection(connectionString);
            _logger.LogDebug("Initialized SQLiteAsyncConnection targeting {Path}", DatabasePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize SQLite connection to {Path}", DatabasePath);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        if (_isInitialized)
        {
            return;
        }

        await _initLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_isInitialized)
            {
                return;
            }

            _logger.LogInformation("Starting database initialization at {Path}", DatabasePath);

            // Configure performance PRAGMAs safely
            try
            {
                await Connection.ExecuteScalarAsync<string>("PRAGMA journal_mode = WAL;").ConfigureAwait(false);
                await Connection.ExecuteScalarAsync<string>("PRAGMA synchronous = NORMAL;").ConfigureAwait(false);
                await Connection.ExecuteScalarAsync<string>("PRAGMA foreign_keys = ON;").ConfigureAwait(false);
                await Connection.ExecuteScalarAsync<string>("PRAGMA busy_timeout = 5000;").ConfigureAwait(false);
            }
            catch (Exception pex)
            {
                _logger.LogWarning(pex, "Could not apply one or more SQLite PRAGMA statements, continuing with defaults.");
            }

            // Create primary entity tables
            await Connection.CreateTableAsync<CachedFileHash>().ConfigureAwait(false);
            await Connection.CreateTableAsync<ScanHistoryEntity>().ConfigureAwait(false);
            await Connection.CreateTableAsync<FileOperationEntity>().ConfigureAwait(false);
            await Connection.CreateTableAsync<ScanProfileEntity>().ConfigureAwait(false);
            await Connection.CreateTableAsync<SettingEntity>().ConfigureAwait(false);

            // Create composite indexes for high-frequency search queries
            await Connection.ExecuteAsync(
                "CREATE INDEX IF NOT EXISTS IX_CachedFileHashes_Path_Size_Date ON CachedFileHashes(FilePath, FileSize, ModifiedDate);")
                .ConfigureAwait(false);

            await Connection.ExecuteAsync(
                "CREATE INDEX IF NOT EXISTS IX_FileOperations_Timestamp ON FileOperations(Timestamp DESC);")
                .ConfigureAwait(false);

            await Connection.ExecuteAsync(
                "CREATE INDEX IF NOT EXISTS IX_ScanHistories_StartTime ON ScanHistories(StartTime DESC);")
                .ConfigureAwait(false);

            _isInitialized = true;
            _logger.LogInformation("Database tables and indexes initialized successfully at {Path}", DatabasePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fatal error occurred while creating database tables at {Path}", DatabasePath);
            throw;
        }
        finally
        {
            _initLock.Release();
        }
    }

    /// <inheritdoc/>
    public async Task CloseAsync()
    {
        try
        {
            await Connection.CloseAsync().ConfigureAwait(false);
            _logger.LogInformation("Closed SQLite database connection at {Path}", DatabasePath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Exception encountered while closing database connection");
        }
    }

    /// <inheritdoc/>
    public async Task VacuumAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Executing VACUUM on database {Path}", DatabasePath);
            await Connection.ExecuteAsync("VACUUM;").ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to vacuum database {Path}", DatabasePath);
            throw;
        }
    }

    /// <inheritdoc/>
    public Task<long> GetDatabaseSizeBytesAsync()
    {
        try
        {
            if (File.Exists(DatabasePath))
            {
                var fileInfo = new FileInfo(DatabasePath);
                return Task.FromResult(fileInfo.Length);
            }
            return Task.FromResult(0L);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not determine file size for database {Path}", DatabasePath);
            return Task.FromResult(0L);
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _initLock.Dispose();
        await CloseAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _initLock.Dispose();
        try
        {
            Connection.CloseAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error closing connection synchronously during Dispose");
        }
        GC.SuppressFinalize(this);
    }
}
