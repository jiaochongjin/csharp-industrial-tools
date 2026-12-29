using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using SinsegyeRteManager.ViewModels;

namespace SinsegyeRteManager.Views.Pages;

/// <summary>
/// 命令行终端页：左侧导航进入，显示实时日志并可执行手动 SSH 命令；与主窗口共享 MainViewModel 的日志和连接。
/// </summary>
public partial class TerminalPage : Page
{
    private readonly MainViewModel _viewModel;
    private bool _scrollPending;

    public TerminalPage(MainViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel;
        DataContext = viewModel;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _viewModel.Logs.CollectionChanged -= OnLogsChanged;
        _viewModel.Logs.CollectionChanged += OnLogsChanged;
        ScrollTerminalToEnd();
        FocusCommandInput();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _viewModel.Logs.CollectionChanged -= OnLogsChanged;
    }

    /// <summary>把焦点放到命令输入框末尾；未连接时输入框禁用，不抢焦点。</summary>
    private void FocusCommandInput()
    {
        if (!CommandBox.IsEnabled)
        {
            return;
        }

        Dispatcher.BeginInvoke(() =>
        {
            CommandBox.Focus();
            CommandBox.CaretIndex = CommandBox.Text.Length;
        }, DispatcherPriority.Input);
    }

    // ===== 终端日志自动滚底 =====

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if ((e.Action != NotifyCollectionChangedAction.Add && e.Action != NotifyCollectionChangedAction.Reset) || _scrollPending)
        {
            return;
        }

        // 集合变更事件里直接 ScrollIntoView 会触发容器生成器重入，连续追加日志时可能抛
        // “ItemsControl 与它的项源不一致”，所以推迟到 UI 线程空闲时再滚动到底部。
        _scrollPending = true;
        Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(ScrollTerminalToEnd));
    }

    private void ScrollTerminalToEnd()
    {
        _scrollPending = false;
        var count = TerminalLogList.Items.Count;
        if (count > 0)
        {
            TerminalLogList.ScrollIntoView(TerminalLogList.Items[count - 1]);
        }
    }

    // ===== 终端输入框按键 =====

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