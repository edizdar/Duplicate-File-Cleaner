using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace DuplicateSlayer.App.Services;

/// <summary>
/// Service managing page navigation within the app.
/// </summary>
public partial class NavigationService : ObservableObject
{
    private readonly Dictionary<string, Func<object>> _viewModelFactories = new();

    [ObservableProperty]
    private object? _currentView;

    [ObservableProperty]
    private string _currentPageTitle = "Ana Sayfa";

    [ObservableProperty]
    private string _currentPageKey = "dashboard";

    /// <summary>
    /// Registers a ViewModel factory for a given page key.
    /// </summary>
    public void RegisterPage(string key, Func<object> factory)
    {
        _viewModelFactories[key] = factory;
    }

    /// <summary>
    /// Navigates to the specified page.
    /// </summary>
    [RelayCommand]
    public void NavigateTo(string pageKey)
    {
        if (_viewModelFactories.TryGetValue(pageKey, out var factory))
        {
            CurrentView = factory();
            CurrentPageKey = pageKey;
            CurrentPageTitle = pageKey switch
            {
                "dashboard" => "Ana Sayfa",
                "scan-setup" => "Tarama Ayarları",
                "scan-results" => "Tarama Sonuçları",
                "image-compare" => "Resim Karşılaştırma",
                "audio-compare" => "Müzik Karşılaştırma",
                "video-compare" => "Video Karşılaştırma",
                "folder-compare" => "Klasör Karşılaştırma",
                "file-watcher" => "Gerçek Zamanlı İzleme",
                "scheduler" => "Zamanlanmış Taramalar",
                "settings" => "Ayarlar",
                _ => pageKey
            };
        }
    }
}
