using System.Windows;
using NetScan.Services;
using NetScan.ViewModels;
using NetScan.Views.Pages;
using Wpf.Ui.Controls;

namespace NetScan.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService)
    {
        InitializeComponent();

        _viewModel = viewModel;
        _themeService = themeService;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        viewModel.NavigationRequested += OnNavigationRequested;
        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(DiscoveryPage));
            }
        };
        Closed += (_, _) =>
        {
            viewModel.NavigationRequested -= OnNavigationRequested;
            _themeService.DetachWindow();
        };
    }

    private void OnNavigationRequested(AppPage page)
    {
        Type pageType = page switch
        {
            AppPage.Discovery => typeof(DiscoveryPage),
            AppPage.PortScan => typeof(PortScanPage),
            AppPage.Logs => typeof(LogPage),
            _ => typeof(AboutPage)
        };

        RootNavigation.Navigate(pageType);
    }
}