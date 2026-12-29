using Tools.Wpf.Common.Behaviors;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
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

        PreviewKeyDown += OnWindowPreviewKeyDown;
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

    /// <summary>桌面标准快捷键：Ctrl+F 聚焦页面搜索（侧边栏折叠时先展开）。</summary>
    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != 0 && e.Key == Key.F)
        {
            ExpandPaneAndFocusSearch();
            e.Handled = true;
        }
    }

    /// <summary>点击折叠状态下的搜索图标：展开侧边栏并把焦点放到搜索框。</summary>
    private void OnNavSearchCompactClick(object sender, RoutedEventArgs e)
    {
        ExpandPaneAndFocusSearch();
    }

    /// <summary>展开侧边栏并聚焦搜索框；侧边栏处于折叠状态时先展开，等布局更新后再聚焦。</summary>
    private void ExpandPaneAndFocusSearch()
    {
        if (!RootNavigation.IsPaneOpen)
        {
            RootNavigation.IsPaneOpen = true;
        }

        Dispatcher.BeginInvoke(() =>
        {
            NavSearchBox.Focus();
            NavSearchBox.SelectAll();
        }, DispatcherPriority.Input);
    }
}