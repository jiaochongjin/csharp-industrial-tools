using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using Wpf.Ui.Controls;

namespace SinsegyeRteManager.Views;

/// <summary>
/// 主窗口：只负责界面行为（导航切换、自动滚动、终端输入框按键等），业务都在 MainViewModel 里。
/// </summary>
public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;
    private bool _scrollPending;

    public MainWindow(MainViewModel viewModel, IThemeService themeService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        viewModel.Logs.CollectionChanged += OnLogsChanged;

        SourceInitialized += (_, _) => themeService.AttachWindow(this);
        Closed += (_, _) =>
        {
            viewModel.Logs.CollectionChanged -= OnLogsChanged;
            themeService.DetachWindow();
        };
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add || _scrollPending)
        {
            return;
        }

        // 集合变更事件里直接 ScrollIntoView 会触发容器生成器重入，连续追加日志时可能抛
        // “ItemsControl 与它的项源不一致”，所以推迟到 UI 线程空闲时再滚动到底部。
        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(ScrollToEnd));
    }

    private void ScrollToEnd()
    {
        _scrollPending = false;
        ScrollListToEnd(LogList);
        ScrollListToEnd(LogTabList);
    }

    private static void ScrollListToEnd(ListBox list)
    {
        var count = list.Items.Count;
        if (count > 0)
        {
            list.ScrollIntoView(list.Items[count - 1]);
        }
    }

    /// <summary>左侧导航切换：按选中项索引显示对应功能页，切到日志页时滚到底部。</summary>
    private void OnNavigationSelectionChanged(NavigationView sender, RoutedEventArgs e)
    {
        if (sender.SelectedItem is not NavigationViewItem item)
        {
            return;
        }

        var pages = new[] { PageService, PageDeb, PageAsset, PageCpu, PageLog, PageAbout };
        var index = sender.MenuItems.IndexOf(item);
        for (var i = 0; i < pages.Length; i++)
        {
            pages[i].Visibility = i == index ? Visibility.Visible : Visibility.Collapsed;
        }

        if (index == 4)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                ScrollListToEnd(LogList);
                ScrollListToEnd(LogTabList);
            }));
        }
    }

    /// <summary>
    /// 各输入框敲回车直接触发对应操作（Tag 指定动作：连接 / 写入 SN / 写入型号 / 上传并安装 DEB）。
    /// </summary>
    private void OnFieldKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter || DataContext is not MainViewModel vm)
        {
            return;
        }

        e.Handled = true;

        // 端口框是 LostFocus 绑定，回车不会失焦，这里先强制把文本写回数据源
        if (sender is System.Windows.Controls.TextBox textBox)
        {
            textBox.GetBindingExpression(System.Windows.Controls.TextBox.TextProperty)?.UpdateSource();
        }

        ICommand? command = ((sender as FrameworkElement)?.Tag as string) switch
        {
            "Connect" => vm.ConnectCommand,
            "InstallDeb" => vm.InstallDebCommand,
            "WriteSerialNumber" => vm.WriteSerialNumberCommand,
            "WriteProductModel" => vm.WriteProductModelCommand,
            _ => null,
        };

        if (command is not null && command.CanExecute(null))
        {
            command.Execute(null);
        }
    }

    /// <summary>终端输入框：回车执行命令，↑/↓ 翻历史命令。</summary>
    private void OnCommandBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        switch (e.Key)
        {
            case Key.Enter:
                if (vm.SubmitCommandInputCommand.CanExecute(null))
                {
                    vm.SubmitCommandInputCommand.Execute(null);
                }

                e.Handled = true;
                break;

            case Key.Up:
                vm.HistoryPrevious();
                CommandBox.CaretIndex = CommandBox.Text.Length;
                e.Handled = true;
                break;

            case Key.Down:
                vm.HistoryNext();
                CommandBox.CaretIndex = CommandBox.Text.Length;
                e.Handled = true;
                break;
        }
    }
}
