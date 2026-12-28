using Tools.Wpf.Common.Behaviors;
using System.Windows;
using BatchPrinter.Services;
using BatchPrinter.ViewModels;
using BatchPrinter.Views.Pages;
using Wpf.Ui.Controls;

namespace BatchPrinter.Views;

public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService)
    {
        InitializeComponent();
        NavSearchHelper.Attach(RootNavigation, NavSearchBox, NavSearchEmptyHint);

        _viewModel = viewModel;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        SourceInitialized += (_, _) => themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(TasksPage));
            }
        };
        Closed += (_, _) => themeService.DetachWindow();
    }
}