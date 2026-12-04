using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Helpers;
using DuplicateSlayer.Core.Interfaces;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// ViewModel for application settings.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly ICacheService? _cacheService;

    [ObservableProperty]
    private bool _isDarkTheme = true;

    [ObservableProperty]
    private string _selectedLanguage = "Türkçe";

    [ObservableProperty]
    private int _maxParallelism = Environment.ProcessorCount;

    [ObservableProperty]
    private bool _enableFileWatcher;

    [ObservableProperty]
    private bool _enableNotifications = true;

    [ObservableProperty]
    private bool _sendToRecycleBin = true;

    [ObservableProperty]
    private bool _confirmBeforeDelete = true;

    [ObservableProperty]
    private string _defaultMoveFolder = "";

    [ObservableProperty]
    private long _cacheSize;

    [ObservableProperty]
    private string _formattedCacheSize = "0 B";

    [ObservableProperty]
    private string _appVersion = "1.1.0";

    public string[] AvailableLanguages => new[] { "Türkçe", "English" };

    public SettingsViewModel(ICacheService? cacheService = null)
    {
        _cacheService = cacheService;
        _ = LoadCacheStatsAsync();
    }

    private Task LoadCacheStatsAsync()
    {
        return Task.Run(() =>
        {
            try
            {
                string appDataDir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DuplicateSlayer");
                long totalBytes = 0;
                if (System.IO.Directory.Exists(appDataDir))
                {
                    foreach (var file in System.IO.Directory.EnumerateFiles(appDataDir, "*", System.IO.SearchOption.AllDirectories))
                    {
                        try { totalBytes += new System.IO.FileInfo(file).Length; } catch { }
                    }
                }
                CacheSize = totalBytes;
                FormattedCacheSize = ByteSizeFormatter.Format(totalBytes);
            }
            catch
            {
                FormattedCacheSize = "0 B";
            }
        });
    }

    [RelayCommand]
    private void OpenDeveloperWebsite()
    {
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://www.eroldizdar.tr") { UseShellExecute = true });
        }
        catch { }
    }

    [RelayCommand]
    private async Task ClearCacheAsync()
    {
        if (_cacheService != null)
        {
            try
            {
                await _cacheService.ClearCacheAsync();
            }
            catch { }
        }
        ThumbnailService.ClearCache();
        CacheSize = 0;
        FormattedCacheSize = "0 B";
    }

    [RelayCommand]
    private void SelectMoveFolder()
    {
        var dialog = new Microsoft.Win32.OpenFolderDialog
        {
            Title = "Varsayılan Taşıma Klasörü"
        };
        if (dialog.ShowDialog() == true)
            DefaultMoveFolder = dialog.FolderName;
    }

    [RelayCommand]
    private void ResetSettings()
    {
        IsDarkTheme = true;
        SelectedLanguage = "Türkçe";
        MaxParallelism = Environment.ProcessorCount;
        EnableFileWatcher = false;
        EnableNotifications = true;
        SendToRecycleBin = true;
        ConfirmBeforeDelete = true;
        DefaultMoveFolder = "";
    }
}
