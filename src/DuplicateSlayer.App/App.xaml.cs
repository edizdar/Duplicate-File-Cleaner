using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.App.ViewModels;
using DuplicateSlayer.App.Views;
using DuplicateSlayer.Core.Interfaces;
using DuplicateSlayer.Scanning;
using DuplicateSlayer.Comparison.Hashing;
using DuplicateSlayer.FileOps;
using DuplicateSlayer.Monitor;
using DuplicateSlayer.Scheduler;
using DuplicateSlayer.Storage;
using DuplicateSlayer.Storage.Extensions;
using Serilog;

namespace DuplicateSlayer.App;

/// <summary>
/// Application entry point with dependency injection setup.
/// </summary>
public partial class App : Application
{
    private static IHost? _host;

    /// <summary>
    /// Gets the service provider for dependency injection.
    /// </summary>
    public static IServiceProvider Services => _host!.Services;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Configure Serilog
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(
                System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DuplicateSlayer", "logs", "app-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7)
            .CreateLogger();

        AppDomain.CurrentDomain.UnhandledException += (s, args) =>
        {
            Log.Fatal(args.ExceptionObject as Exception, "AppDomain Unhandled Exception");
        };

        DispatcherUnhandledException += (s, args) =>
        {
            Log.Fatal(args.Exception, "Dispatcher Unhandled Exception");
            args.Handled = true;
            MessageBox.Show($"Beklenmeyen bir hata oluştu:\n{args.Exception.Message}", "Duplicate File Cleaner — Hata", MessageBoxButton.OK, MessageBoxImage.Error);
        };

        TaskScheduler.UnobservedTaskException += (s, args) =>
        {
            Log.Error(args.Exception, "Unobserved Task Exception");
        };

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                // Main Window
                services.AddSingleton<MainWindow>();

                // Database & Storage
                services.AddDuplicateSlayerStorage();

                // Core Services
                services.AddSingleton<IFileScanner, FileScanner>();
                services.AddSingleton<IFileComparer, HashComparerService>();
                services.AddSingleton<IHardLinkService, HardLinkService>();
                services.AddSingleton<IUndoService, UndoService>();
                services.AddSingleton<IReportGenerator, ReportGenerator>();
                services.AddSingleton<IFileHandler, FileActionService>();
                services.AddSingleton<ISelectionAssistant, SelectionAssistant>();

                // Monitor & Scheduler Services
                services.AddSingleton<IFileWatcherService, FileWatcherService>();
                services.AddSingleton<INotificationService, NotificationService>();
                services.AddSingleton<IScanSchedulerService, ScanSchedulerService>();

                // App Services
                services.AddSingleton<NavigationService>();
                services.AddSingleton<ScanOrchestratorService>();

                // ViewModels
                services.AddTransient<DashboardViewModel>();
                services.AddTransient<ScanSetupViewModel>();
                services.AddSingleton<ScanResultsViewModel>();
                services.AddTransient<SettingsViewModel>();
                services.AddTransient<ImageCompareViewModel>();
                services.AddTransient<AudioCompareViewModel>();
                services.AddTransient<VideoCompareViewModel>();
                services.AddTransient<FolderCompareViewModel>();
                services.AddSingleton<FileWatcherViewModel>();
                services.AddSingleton<SchedulerViewModel>();
                services.AddSingleton<MainWindowViewModel>();

                // Views
                services.AddTransient<DashboardView>();
                services.AddTransient<ScanSetupView>();
                services.AddTransient<ScanResultsView>();
                services.AddTransient<SettingsView>();
                services.AddTransient<ImageCompareView>();
                services.AddTransient<AudioCompareView>();
                services.AddTransient<VideoCompareView>();
                services.AddTransient<FolderCompareView>();
                services.AddTransient<FileWatcherView>();
                services.AddTransient<SchedulerView>();
            })
            .Build();

        await _host.StartAsync();

        // Initialize database safely
        try
        {
            var db = Services.GetRequiredService<DuplicateSlayer.Storage.Interfaces.IAppDatabase>();
            await db.InitializeAsync();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Initial database initialization warning: {Message}", ex.Message);
        }

        // Display MainWindow explicitly
        var mainWindow = Services.GetRequiredService<MainWindow>();
        MainWindow = mainWindow;
        mainWindow.Closed += (s, ev) =>
        {
            Log.Information("MainWindow.Closed event fired");
            Shutdown();
        };
        mainWindow.Show();
        ShutdownMode = ShutdownMode.OnMainWindowClose;

        Log.Information("DuplicateSlayer started successfully and window displayed");
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        Log.Information("App.OnExit triggered, ExitCode: {ExitCode}", e.ApplicationExitCode);
        if (_host != null)
        {
            await _host.StopAsync();
            _host.Dispose();
        }
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
