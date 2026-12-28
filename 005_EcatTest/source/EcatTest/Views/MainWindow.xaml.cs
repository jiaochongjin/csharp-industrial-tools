using Tools.Wpf.Common.Behaviors;
using System.Windows;
using EcatTest.Services;
using EcatTest.ViewModels;
using EcatTest.Views.Pages;
using Wpf.Ui.Controls;

namespace EcatTest.Views;

public partial class MainWindow : FluentWindow
{
    private readonly IThemeService _themeService;

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService)
    {
        InitializeComponent();
        NavSearchHelper.Attach(RootNavigation, NavSearchBox, NavSearchEmptyHint);

        _themeService = themeService;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(AdapterScanPage));
            }
        };
        Closed += (_, _) => _themeService.DetachWindow();
    }
}