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

namespace Fins.TestApp.Views.Controls;

public partial class SequenceEditorView : UserControl
{
    private NodifyEditor? _editor;

    public event EventHandler? CloseRequested;
    public event EventHandler? FullscreenRequested;

    public SequenceEditorView()
    {
        InitializeComponent();
        Loaded += (_, _) => FitEditor();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => CloseRequested?.Invoke(this, EventArgs.Empty);

    private void OnFullscreenClick(object sender, RoutedEventArgs e) => FullscreenRequested?.Invoke(this, EventArgs.Empty);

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

    /// <summary>把整张流程图缩放适配到当前画布视口。</summary>
    public void FitEditor()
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
            && DataContext is AxisSequenceViewModel axis)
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
