using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Storage.Interfaces;

namespace DuplicateSlayer.Storage.Extensions;

/// <summary>
/// Extension methods for registering DuplicateSlayer storage services with dependency injection.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds DuplicateSlayer SQLite storage layer services and repositories to the dependency injection container.
    /// </summary>
    /// <param name="services">The service collection to augment.</param>
    /// <param name="customDatabasePath">Optional custom path for the SQLite database file. If omitted, default LocalAppData location is used.</param>
    /// <returns>The updated service collection.</returns>
    public static IServiceCollection AddDuplicateSlayerStorage(this IServiceCollection services, string? customDatabasePath = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        // Register Database connection manager as Singleton
        services.AddSingleton<IAppDatabase>(sp =>
        {
            var logger = sp.GetService<ILogger<AppDatabase>>();
            return new AppDatabase(customDatabasePath, logger);
        });

        // Register Cache Service
        services.AddSingleton<CacheService>();
        services.AddSingleton<ICacheService>(sp => sp.GetRequiredService<CacheService>());

        // Register Scan History Repository
        services.AddSingleton<ScanHistoryRepository>();
        services.AddSingleton<IScanHistoryRepository>(sp => sp.GetRequiredService<ScanHistoryRepository>());
        services.AddSingleton<IScanHistoryService>(sp => sp.GetRequiredService<ScanHistoryRepository>());

        // Register File Operations Repository
        services.AddSingleton<IFileOperationRepository, FileOperationRepository>();

        // Register Profiles Repository
        services.AddSingleton<IProfileRepository, ProfileRepository>();

        // Register Settings Repository
        services.AddSingleton<ISettingsRepository, SettingsRepository>();

        return services;
    }
}
