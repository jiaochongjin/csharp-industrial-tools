using Tools.Wpf.Common.Behaviors;
using System.Windows;
using System.Windows.Input;
using Fins.TestApp.Services;
using Fins.TestApp.ViewModels;
using Fins.TestApp.Views.Pages;
using Wpf.Ui.Controls;

namespace Fins.TestApp.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService)
    {
        InitializeComponent();
        NavSearchHelper.Attach(RootNavigation, NavSearchBox, NavSearchEmptyHint);

        _viewModel = viewModel;
        _themeService = themeService;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        SourceInitialized += (_, _) => _themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(AxisPage));
            }
        };
        Closed += (_, _) => _themeService.DetachWindow();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F11)
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                e.Handled = true;
            }
        };
    }
}
