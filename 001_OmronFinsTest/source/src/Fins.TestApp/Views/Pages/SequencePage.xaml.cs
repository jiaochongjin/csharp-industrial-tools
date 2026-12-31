using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using Fins.Core.Sequencing;
using Fins.TestApp.ViewModels;
using Microsoft.Win32;
using Nodify;

namespace Fins.TestApp.Views.Pages;

public partial class SequencePage : Page
{
    private NodifyEditor? _editor;
    private MainWindow? _hostWindow;

    public SequencePage(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
    }

    private void OnPageLoaded(object sender, RoutedEventArgs e)
    {
        UpdateEditorViewport();
        FitEditor();
        if (_hostWindow is null && Window.GetWindow(this) is MainWindow mainWindow)
        {
            _hostWindow = mainWindow;
            _hostWindow.SequenceFullscreenChanged += OnSequenceFullscreenChanged;
        }
    }

    private void OnSequenceFullscreenChanged(bool fullscreen)
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            UpdateEditorViewport();
            FitEditor();
        }), DispatcherPriority.Loaded);
    }

    /// <summary>内容区尺寸变化（窗口缩放、侧边栏展开/折叠）时刷新设计画布：等比缩放并铺满可用区域，避免居中留白。</summary>
    private void OnPageRootSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (UpdateEditorViewport())
        {
            FitEditor();
        }
    }

    private bool UpdateEditorViewport()
    {
        if (DataContext is not MainViewModel vm
            || PageRoot.ActualWidth <= 1
            || PageRoot.ActualHeight <= 1)
        {
            return false;
        }

        double oldWidth = vm.EditorCanvasWidth;
        double oldHeight = vm.EditorCanvasHeight;
        vm.FitEditorCanvasToViewport(PageRoot.ActualWidth, PageRoot.ActualHeight);
        return Math.Abs(vm.EditorCanvasWidth - oldWidth) > 0.5 || Math.Abs(vm.EditorCanvasHeight - oldHeight) > 0.5;
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
        {
            _hostWindow.SequenceFullscreenChanged -= OnSequenceFullscreenChanged;
            _hostWindow = null;
        }
    }

    private void OnToggleFullscreenClick(object sender, RoutedEventArgs e)
    {
        if (Window.GetWindow(this) is MainWindow mainWindow)
        {
            mainWindow.ToggleSequenceFullscreen();
        }
    }

    private void OnEditorLoaded(object sender, RoutedEventArgs e)
    {
        _editor = sender as NodifyEditor;
        FitEditor();
    }

    /// <summary>在画布上右键节点/连线时弹出删除菜单（Nodify 会拦截控件自带的 ContextMenu 并用右键平移画布，故在编辑器预览按下事件中统一处理）。</summary>
    private void OnEditorPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not NodifyEditor editor
            || editor.DataContext is not AxisSequenceViewModel axis
            || FindFlowItem(e.OriginalSource as DependencyObject, editor) is not { } target)
        {
            return;
        }

        var menu = new ContextMenu
        {
            PlacementTarget = editor,
            Placement = PlacementMode.MousePoint
        };
        var item = new MenuItem { Header = target is SequenceNodeViewModel ? "删除节点" : "删除连线" };
        item.Click += (_, _) =>
        {
            if (target is SequenceNodeViewModel)
            {
                if (axis.DeleteNodeCommand.CanExecute(target))
                {
                    axis.DeleteNodeCommand.Execute(target);
                }
            }
            else if (axis.RemoveConnectionCommand.CanExecute(target))
            {
                axis.RemoveConnectionCommand.Execute(target);
            }
        };
        menu.Items.Add(item);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private static object? FindFlowItem(DependencyObject? source, DependencyObject stopAt)
    {
        while (source is not null && !ReferenceEquals(source, stopAt))
        {
            if (source is FrameworkElement fe)
            {
                if (fe.DataContext is SequenceNodeViewModel or SequenceConnectionViewModel)
                {
                    return fe.DataContext;
                }
            }
            else if (source is FrameworkContentElement fce)
            {
                if (fce.DataContext is SequenceNodeViewModel or SequenceConnectionViewModel)
                {
                    return fce.DataContext;
                }
            }

            source = source is Visual or Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }

        return null;
    }

    /// <summary>把整张流程图缩放适配到当前画布视口（窗口/轴切换/新增节点后调用）。</summary>
    private void FitEditor()
    {
        var editor = _editor;
        if (editor is null)
        {
            return;
        }

        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (editor.Items.Count > 0)
            {
                editor.FitToScreen();
            }
        }), DispatcherPriority.Background);
    }

    private void OnFitViewClick(object sender, RoutedEventArgs e) => FitEditor();

    private void OnNewSequenceClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        string? title = PromptSequenceName(vm.SuggestNextSequenceName());
        if (title is not null)
        {
            vm.CreateSequence(title);
        }

        e.Handled = true;
    }

    /// <summary>新建序列名称输入框：默认填下一个轴代号名称（如“轴 C 测试序列”），用户可改成任意名称。</summary>
    private string? PromptSequenceName(string defaultName)
    {
        var box = new TextBox
        {
            Text = defaultName,
            MinWidth = 320,
            Padding = new Thickness(8, 5, 8, 5),
            FontSize = 13,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var okButton = new Button { Content = "创建", IsDefault = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 8, 0) };
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var panel = new StackPanel { Margin = new Thickness(20, 18, 20, 18) };
        panel.Children.Add(new TextBlock { Text = "序列名称", FontSize = 12.5, Foreground = Brushes.Gray, Margin = new Thickness(0, 0, 0, 6) });
        panel.Children.Add(box);
        panel.Children.Add(new TextBlock { Text = "创建后卡片会出现在序列列表中；右键卡片选择“编辑”可设计流程。", FontSize = 11.5, Foreground = Brushes.Gray, Margin = new Thickness(0, 8, 0, 0) });
        panel.Children.Add(buttons);

        var dialog = new Window
        {
            Title = "新建测试序列",
            Owner = Window.GetWindow(this),
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            SizeToContent = SizeToContent.WidthAndHeight,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            Content = panel
        };

        string? result = null;
        okButton.Click += (_, _) =>
        {
            string value = box.Text.Trim();
            if (value.Length == 0)
            {
                box.Focus();
                return;
            }

            result = value;
            dialog.DialogResult = true;
        };
        dialog.Loaded += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };

        return dialog.ShowDialog() == true ? result : null;
    }

    private void OnOpenSequenceClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        string sequencesDirectory = SequenceLibraryStore.GetSequencesDirectory(vm.ConfigDirectory);
        var dialog = new OpenFileDialog
        {
            Title = "打开测试序列",
            Filter = "测试序列 (*.json)|*.json|所有文件 (*.*)|*.*",
            InitialDirectory = Directory.Exists(sequencesDirectory) ? sequencesDirectory
                : Directory.Exists(vm.ConfigDirectory) ? vm.ConfigDirectory : string.Empty,
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            vm.OpenSequenceFromFile(dialog.FileName);
        }

        e.Handled = true;
    }

    private void OnSaveSequenceClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: AxisSequenceViewModel axis } || !axis.CanEdit)
        {
            return;
        }

        if (!axis.IsUntitled)
        {
            axis.SaveSequence();
            FitEditor();
            e.Handled = true;
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "保存测试序列",
            Filter = "测试序列 (*.json)|*.json|所有文件 (*.*)|*.*",
            InitialDirectory = Directory.Exists(axis.ConfigDirectory) ? axis.ConfigDirectory : string.Empty,
            FileName = axis.DefaultSuggestedFileName,
            DefaultExt = ".json",
            AddExtension = true,
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
        {
            axis.SaveSequence(dialog.FileName);
            FitEditor();
        }

        e.Handled = true;
    }

    /// <summary>右键序列卡片弹出菜单：选择“编辑”才显示该序列的流程图画布（运行/停止直接在卡片按钮上操作）。</summary>
    private void OnSequenceCardMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: AxisSequenceViewModel axis } element
            || DataContext is not MainViewModel vm)
        {
            return;
        }

        var menu = new ContextMenu
        {
            PlacementTarget = element,
            Placement = PlacementMode.MousePoint
        };
        var editItem = new MenuItem { Header = "编辑", IsEnabled = axis.CanManageSequence };
        editItem.Click += (_, _) =>
        {
            vm.EditSequence(axis);
            Dispatcher.BeginInvoke(new Action(FitEditor), DispatcherPriority.Loaded);
        };
        menu.Items.Add(editItem);
        menu.IsOpen = true;
        e.Handled = true;
    }

    private void OnCloseSequenceEditorClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.CloseSequenceEditor();
        }

        e.Handled = true;
    }

    private void OnPaletteItemMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || sender is not FrameworkElement { DataContext: SequencePaletteItemViewModel item } element)
        {
            return;
        }

        var data = new DataObject(typeof(SequencePaletteItemViewModel), item);
        DragDrop.DoDragDrop(element, data, DragDropEffects.Copy);
        e.Handled = true;
    }

    private void OnPaletteAddClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SequencePaletteItemViewModel item }
            && DataContext is MainViewModel { SelectedSequence: { } axis })
        {
            var (x, y) = TestSequenceGraph.NextFreePosition(axis.Nodes.Select(n => n.Step).ToList());
            axis.AddNode(item.Kind, x, y);
            FitEditor();
            e.Handled = true;
        }
    }

    private void OnEditorDrop(object sender, DragEventArgs e)
    {
        if (sender is NodifyEditor editor
            && editor.DataContext is AxisSequenceViewModel axis
            && e.Data.GetData(typeof(SequencePaletteItemViewModel)) is SequencePaletteItemViewModel item)
        {
            Point location = editor.GetLocationInsideEditor(e);
            axis.AddNode(item.Kind, location.X, location.Y);
            e.Handled = true;
        }
    }
}