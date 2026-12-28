using Tools.Wpf.Common.Behaviors;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using SinsegyeRteManager.Services;
using SinsegyeRteManager.ViewModels;
using SinsegyeRteManager.Views.Pages;
using Wpf.Ui.Controls;

namespace SinsegyeRteManager.Views;

/// <summary>
/// 主窗口：只负责界面行为（导航、终端自动滚动、终端输入框按键等），业务都在 MainViewModel 里。
/// </summary>
public partial class MainWindow : FluentWindow
{
    private readonly MainViewModel _viewModel;
    private bool _scrollPending;

    public MainWindow(MainViewModel viewModel, IServiceProvider serviceProvider, IThemeService themeService)
    {
        InitializeComponent();
        NavSearchHelper.Attach(RootNavigation, NavSearchBox, NavSearchEmptyHint);
        _viewModel = viewModel;
        DataContext = viewModel;

        RootNavigation.SetServiceProvider(serviceProvider);

        viewModel.Logs.CollectionChanged += OnLogsChanged;

        SourceInitialized += (_, _) => themeService.AttachWindow(this);
        Loaded += (_, _) =>
        {
            if (RootNavigation.SelectedItem is null)
            {
                RootNavigation.Navigate(typeof(RteServicePage));
            }
        };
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

    /// <summary>连接设置输入框敲回车直接触发对应操作（Tag 指定动作）。</summary>
    private void OnFieldKeyDown(object sender, KeyEventArgs e) => FieldEnterHelper.Handle(sender, e);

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