using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Fins.AvaloniaApp.ViewModels;
using Fins.Core.Sequencing;
using Nodify.Avalonia;

namespace Fins.AvaloniaApp.Views.Pages;

public partial class SequencePage : UserControl
{
    private NodifyEditor? _editor;
    private MainWindow? _hostWindow;

    private static readonly DataFormat<SequencePaletteItemViewModel> DragFormat =
        DataFormat.CreateInProcessFormat<SequencePaletteItemViewModel>(nameof(SequencePaletteItemViewModel));

    public SequencePage()
    {
        InitializeComponent();
        AddHandler(DragDrop.DropEvent, OnEditorDrop, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerPressedEvent, OnPagePointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        Loaded += OnPageLoaded;
        Unloaded += OnPageUnloaded;
        PageRoot.SizeChanged += OnPageRootSizeChanged;
    }

    private void OnPageLoaded(object? sender, RoutedEventArgs e)
    {
        UpdateEditorViewport();
        FitEditor();
        if (_hostWindow is null && TopLevel.GetTopLevel(this) is MainWindow mainWindow)
        {
            _hostWindow = mainWindow;
            _hostWindow.SequenceFullscreenChanged += OnSequenceFullscreenChanged;
        }
    }

    private void OnPageUnloaded(object? sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
        {
            _hostWindow.SequenceFullscreenChanged -= OnSequenceFullscreenChanged;
            _hostWindow = null;
        }
    }

    private void OnSequenceFullscreenChanged(bool fullscreen)
    {
        Dispatcher.UIThread.Post(() =>
        {
            UpdateEditorViewport();
            FitEditor();
        }, DispatcherPriority.Background);
    }

    /// <summary>内容区尺寸变化（窗口缩放、侧边栏展开/折叠）时刷新设计画布：等比缩放并铺满可用区域，避免居中留白。</summary>
    private void OnPageRootSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (UpdateEditorViewport())
        {
            FitEditor();
        }
    }

    private bool UpdateEditorViewport()
    {
        if (DataContext is not MainViewModel vm
            || PageRoot.Bounds.Width <= 1
            || PageRoot.Bounds.Height <= 1)
        {
            return false;
        }

        double oldWidth = vm.EditorCanvasWidth;
        double oldHeight = vm.EditorCanvasHeight;
        vm.FitEditorCanvasToViewport(PageRoot.Bounds.Width, PageRoot.Bounds.Height);
        return Math.Abs(vm.EditorCanvasWidth - oldWidth) > 0.5 || Math.Abs(vm.EditorCanvasHeight - oldHeight) > 0.5;
    }

    private void OnToggleFullscreenClick(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow mainWindow)
        {
            mainWindow.ToggleSequenceFullscreen();
        }
    }

    private void OnEditorLoaded(object? sender, RoutedEventArgs e)
    {
        _editor = sender as NodifyEditor;
        FitEditor();
    }

    /// <summary>把整张流程图缩放适配到当前画布视口（窗口/轴切换/新增节点后调用）。</summary>
    private void FitEditor()
    {
        var editor = _editor;
        if (editor is null)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (editor.Items.Count > 0)
            {
                editor.FitToScreen();
            }
        }, DispatcherPriority.Background);
    }

    private void OnFitViewClick(object? sender, RoutedEventArgs e) => FitEditor();

    private async void OnNewSequenceClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm)
        {
            return;
        }

        string? title = await PromptSequenceNameAsync(vm.SuggestNextSequenceName());
        if (title is not null)
        {
            vm.CreateSequence(title);
        }

        e.Handled = true;
    }

    /// <summary>新建序列名称输入框：默认填下一个轴代号名称（如“轴 C 测试序列”），用户可改成任意名称。</summary>
    private async Task<string?> PromptSequenceNameAsync(string defaultName)
    {
        var owner = TopLevel.GetTopLevel(this) as Window;

        var box = new TextBox
        {
            Text = defaultName,
            MinWidth = 320,
            Padding = new Thickness(8, 5, 8, 5),
            FontSize = 13,
            VerticalContentAlignment = Avalonia.Layout.VerticalAlignment.Center
        };
        var okButton = new Button { Content = "创建", IsDefault = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var cancelButton = new Button { Content = "取消", IsCancel = true, MinWidth = 80, Padding = new Thickness(12, 5, 12, 5) };
        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Spacing = 8,
            Margin = new Thickness(0, 14, 0, 0)
        };
        buttons.Children.Add(okButton);
        buttons.Children.Add(cancelButton);

        var panel = new StackPanel { Margin = new Thickness(20, 18, 20, 18), Spacing = 6 };
        panel.Children.Add(new TextBlock { Text = "序列名称", FontSize = 12.5, Foreground = Avalonia.Media.Brushes.Gray });
        panel.Children.Add(box);
        panel.Children.Add(new TextBlock
        {
            Text = "创建后卡片会出现在序列列表中；右键卡片选择“编辑”可设计流程。",
            FontSize = 11.5,
            Foreground = Avalonia.Media.Brushes.Gray,
            TextWrapping = Avalonia.Media.TextWrapping.Wrap
        });
        panel.Children.Add(buttons);

        var dialog = new Window
        {
            Title = "新建测试序列",
            Width = 420,
            SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false,
            ShowInTaskbar = false,
            Content = panel
        };

        string? result = null;
        okButton.Click += (_, _) =>
        {
            string value = box.Text?.Trim() ?? string.Empty;
            if (value.Length == 0)
            {
                box.Focus();
                return;
            }

            result = value;
            dialog.Close();
        };
        cancelButton.Click += (_, _) => dialog.Close();
        dialog.Opened += (_, _) =>
        {
            box.Focus();
            box.SelectAll();
        };

        if (owner is not null)
        {
            await dialog.ShowDialog(owner);
        }
        else
        {
            dialog.Show();
        }

        return result;
    }

    private async void OnOpenSequenceClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel vm || TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        string sequencesDirectory = SequenceLibraryStore.GetSequencesDirectory(vm.ConfigDirectory);
        string initialDirectory = Directory.Exists(sequencesDirectory) ? sequencesDirectory : vm.ConfigDirectory;
        IStorageFolder? startFolder = Directory.Exists(initialDirectory)
            ? await top.StorageProvider.TryGetFolderFromPathAsync(initialDirectory)
            : null;
        var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "打开测试序列",
            AllowMultiple = false,
            SuggestedStartLocation = startFolder,
            FileTypeFilter = new[]
            {
                new FilePickerFileType("测试序列") { Patterns = new[] { "*.json" } }
            }
        });
        if (files.Count == 0)
        {
            return;
        }

        string? path = files[0].TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            vm.OpenSequenceFromFile(path);
        }

        e.Handled = true;
    }

    private async void OnSaveSequenceClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: AxisSequenceViewModel axis } || !axis.CanEdit)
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

        if (TopLevel.GetTopLevel(this) is not { } top)
        {
            return;
        }

        IStorageFolder? startFolder = Directory.Exists(axis.ConfigDirectory)
            ? await top.StorageProvider.TryGetFolderFromPathAsync(axis.ConfigDirectory)
            : null;
        IStorageFile? file = await top.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "保存测试序列",
            SuggestedFileName = axis.DefaultSuggestedFileName,
            DefaultExtension = "json",
            SuggestedStartLocation = startFolder,
            ShowOverwritePrompt = true,
            FileTypeChoices = new[]
            {
                new FilePickerFileType("测试序列") { Patterns = new[] { "*.json" } }
            }
        });
        string? path = file?.TryGetLocalPath();
        if (!string.IsNullOrWhiteSpace(path))
        {
            axis.SaveSequence(path);
            FitEditor();
        }

        e.Handled = true;
    }

    /// <summary>右键序列卡片弹出菜单：选择“编辑”才显示该序列的流程图画布（运行/停止直接在卡片按钮上操作）。</summary>
    private void OnSequenceCardContextRequested(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: AxisSequenceViewModel axis } control
            || DataContext is not MainViewModel vm)
        {
            return;
        }

        var menu = new ContextMenu { Placement = PlacementMode.Pointer };
        var editItem = new MenuItem { Header = "编辑", IsEnabled = axis.CanManageSequence };
        editItem.Click += (_, _) =>
        {
            vm.EditSequence(axis);
            Dispatcher.UIThread.Post(FitEditor, DispatcherPriority.Background);
        };
        menu.Items.Add(editItem);
        menu.Open(control);
        e.Handled = true;
    }

    private void OnCloseSequenceEditorClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.CloseSequenceEditor();
        }

        e.Handled = true;
    }

    private void OnPaletteItemPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(null).Properties.IsLeftButtonPressed
            && sender is Control { DataContext: SequencePaletteItemViewModel item })
        {
            if (e.Source is Visual v && v.FindAncestorOfType<Button>(includeSelf: true) is not null)
            {
                return;
            }
            BeginPaletteDrag(e, item);
        }
    }

    private void OnPaletteAddClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: SequencePaletteItemViewModel item }
            && DataContext is MainViewModel { SelectedSequence: { } axis })
        {
            var (x, y) = TestSequenceGraph.NextFreePosition(axis.Nodes.Select(n => n.Step).ToList());
            axis.AddNode(item.Kind, x, y);
            FitEditor();
            e.Handled = true;
        }
    }

    private static async void BeginPaletteDrag(PointerPressedEventArgs pressedArgs, SequencePaletteItemViewModel item)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(DragFormat, item));
        try
        {
            await DragDrop.DoDragDropAsync(pressedArgs, data, DragDropEffects.Copy);
        }
        catch
        {
            // 拖放被取消或当前环境不支持时忽略，不影响画布已有操作
        }
    }

    /// <summary>右键节点/连线时弹出删除菜单（在隧道阶段拦截，避免被画布的右键平移/框选吞掉）。</summary>
    private void OnPagePointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is not Visual sourceVisual
            || sourceVisual.FindAncestorOfType<NodifyEditor>(includeSelf: true) is not { } editor
            || editor.DataContext is not AxisSequenceViewModel axis
            || !e.GetCurrentPoint(editor).Properties.IsRightButtonPressed)
        {
            return;
        }

        object? target = null;
        for (Visual? visual = sourceVisual; visual is not null && !ReferenceEquals(visual, editor); visual = visual.GetVisualParent())
        {
            if (visual is StyledElement { DataContext: SequenceNodeViewModel or SequenceConnectionViewModel } element)
            {
                target = element.DataContext;
                break;
            }
        }

        if (target is null)
        {
            return;
        }

        var menu = new ContextMenu { Placement = PlacementMode.Pointer };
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
        menu.Open(editor);
        e.Handled = true;
    }

    private void OnEditorDrop(object? sender, DragEventArgs e)
    {
        NodifyEditor? editor = (e.Source as Visual)?.FindAncestorOfType<NodifyEditor>(includeSelf: true);
        if (editor?.DataContext is AxisSequenceViewModel axis
            && e.DataTransfer.TryGetValue(DragFormat) is { } item)
        {
            Point location = editor.GetLocationInsideEditor(e);
            axis.AddNode(item.Kind, location.X, location.Y);
            e.Handled = true;
        }
    }
}