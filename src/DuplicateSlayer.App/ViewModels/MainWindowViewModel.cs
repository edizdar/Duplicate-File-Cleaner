using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DuplicateSlayer.App.Services;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.ViewModels;

/// <summary>
/// ViewModel for the main application window.
/// </summary>
public partial class MainWindowViewModel : ObservableObject
{
    private readonly NavigationService _navigationService;

    [ObservableProperty]
    private string _applicationTitle = "Duplicate File Cleaner (Yinelenen Dosya Temizleyici)";

    [ObservableProperty]
    private string _statusMessage = "Hazır";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private double _overallProgress;

    [ObservableProperty]
    private string _currentPageTitle = "Ana Sayfa";

    public NavigationService Navigation => _navigationService;

    public MainWindowViewModel(NavigationService navigationService)
    {
        _navigationService = navigationService;
        _navigationService.PropertyChanged += (s, e) =>
        {
            if (e.PropertyName == nameof(NavigationService.CurrentPageTitle))
                CurrentPageTitle = _navigationService.CurrentPageTitle;
        };
    }

    [RelayCommand]
    private void NavigateTo(string pageKey)
    {
        _navigationService.NavigateTo(pageKey);
    }
}
