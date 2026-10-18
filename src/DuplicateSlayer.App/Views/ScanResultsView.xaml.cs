using System.Windows;
using System.Windows.Controls;
using DuplicateSlayer.Core.Models;

namespace DuplicateSlayer.App.Views;

public partial class ScanResultsView : UserControl
{
    public ScanResultsView()
    {
        InitializeComponent();
    }

    private void OnTreeViewSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is ViewModels.ScanResultsViewModel vm)
        {
            if (e.NewValue is DuplicateGroup group)
                vm.SelectedGroup = group;
            else if (e.NewValue is ScannedFile file)
                vm.SelectedFile = file;
        }
    }
}
