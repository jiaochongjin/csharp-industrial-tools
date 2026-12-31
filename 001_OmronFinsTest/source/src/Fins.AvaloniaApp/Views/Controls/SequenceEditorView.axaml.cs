using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Fins.AvaloniaApp.ViewModels;
using Fins.Core.Sequencing;
using Nodify.Avalonia;

namespace Fins.AvaloniaApp.Views.Controls;

public partial class SequenceEditorView : UserControl
{
    private NodifyEditor? _editor;

    private static readonly DataFormat<SequencePaletteItemViewModel> DragFormat =
        DataFormat.CreateInProcessFormat<SequencePaletteItemViewModel>(nameof(SequencePaletteItemViewModel));

    public event EventHandler? CloseRequested;
    public event EventHandler? FullscreenRequested;

    public SequenceEditorView()
    {
        InitializeComponent();
        AddHandler(DragDrop.DropEvent, OnEditorDrop, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerPressedEvent, OnEditorPointerPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        Loaded += (_, _) => FitEditor();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void OnFullscreenClick(object? sender, RoutedEventArgs e) => FullscreenRequested?.Invoke(this, EventArgs.Empty);

    private void OnEditorLoaded(object? sender, RoutedEventArgs e)
    {
        _editor = sender as NodifyEditor;
        FitEditor();
    }

    /// <summary>把整张流程图缩放适配到当前画布视口。</summary>
    public void FitEditor()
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
            && DataContext is AxisSequenceViewModel axis)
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
    private void OnEditorPointerPressed(object? sender, PointerPressedEventArgs e)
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
