using System.Windows;
using System.Windows.Controls;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

public partial class PerformanceMonitorPage : Page
{
    private readonly PerformanceMonitorViewModel _viewModel;
    private bool _attached;

    public PerformanceMonitorPage(PerformanceMonitorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_attached)
        {
            return;
        }

        _attached = true;
        _viewModel.AttachPage();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (!_attached)
        {
            return;
        }

        _attached = false;
        _viewModel.DetachPage();
    }
}