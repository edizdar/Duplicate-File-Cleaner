using System.Windows;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Wpf.Ui.Controls;

namespace DuplicateSlayer.App;

/// <summary>
/// Main application window.
/// </summary>
public partial class MainWindow : FluentWindow
{
    public MainWindow()
    {
        InitializeComponent();

        var vm = App.Services.GetRequiredService<MainWindowViewModel>();
        DataContext = vm;

        // Register page factories
        var nav = App.Services.GetRequiredService<NavigationService>();
        nav.RegisterPage("dashboard", () => App.Services.GetRequiredService<DashboardViewModel>());
        nav.RegisterPage("scan-setup", () => App.Services.GetRequiredService<ScanSetupViewModel>());
        nav.RegisterPage("scan-results", () => App.Services.GetRequiredService<ScanResultsViewModel>());
        nav.RegisterPage("image-compare", () => App.Services.GetRequiredService<ImageCompareViewModel>());
        nav.RegisterPage("audio-compare", () => App.Services.GetRequiredService<AudioCompareViewModel>());
        nav.RegisterPage("video-compare", () => App.Services.GetRequiredService<VideoCompareViewModel>());
        nav.RegisterPage("folder-compare", () => App.Services.GetRequiredService<FolderCompareViewModel>());
        nav.RegisterPage("file-watcher", () => App.Services.GetRequiredService<FileWatcherViewModel>());
        nav.RegisterPage("scheduler", () => App.Services.GetRequiredService<SchedulerViewModel>());
        nav.RegisterPage("settings", () => App.Services.GetRequiredService<SettingsViewModel>());

        // Navigate to dashboard on startup
        nav.NavigateTo("dashboard");
    }
}