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
        FitWindowToWorkArea();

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

    /// <summary>
    /// Ensures the initial window size and position always fit cleanly inside the primary screen's
    /// DPI-aware work area so the title bar and close buttons are never pushed off-screen.
    /// </summary>
    private void FitWindowToWorkArea()
    {
        var workArea = SystemParameters.WorkArea;
        if (workArea.Width <= 0 || workArea.Height <= 0)
            return;

        double maxInitialWidth = Math.Max(640, workArea.Width * 0.92);
        double maxInitialHeight = Math.Max(480, workArea.Height * 0.90);

        MinWidth = Math.Min(MinWidth, maxInitialWidth);
        MinHeight = Math.Min(MinHeight, maxInitialHeight);

        Width = Math.Min(Width, maxInitialWidth);
        Height = Math.Min(Height, maxInitialHeight);

        Left = Math.Max(workArea.Left, workArea.Left + (workArea.Width - Width) / 2.0);
        Top = Math.Max(workArea.Top, workArea.Top + (workArea.Height - Height) / 2.0);
    }
}