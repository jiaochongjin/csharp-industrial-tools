using System.Windows;
using System.Windows.Controls;
using EcatTest.ViewModels;

namespace EcatTest.Views.Pages;

public partial class AdapterScanPage : Page
{
    private readonly AdapterScanViewModel _viewModel;
    private bool _loadedOnce;

    public AdapterScanPage(AdapterScanViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_loadedOnce)
        {
            return;
        }

        _loadedOnce = true;
        await _viewModel.InitializeAsync();
    }
}