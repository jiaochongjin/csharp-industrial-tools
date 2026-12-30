using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Fins.Core.Sequencing;
using Fins.TestApp.ViewModels;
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
        FitEditor();
        if (_hostWindow is null && Window.GetWindow(this) is MainWindow mainWindow)
        {
            _hostWindow = mainWindow;
            _hostWindow.SequenceFullscreenChanged += OnSequenceFullscreenChanged;
        }
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        if (_hostWindow is not null)
        {
            _hostWindow.SequenceFullscreenChanged -= OnSequenceFullscreenChanged;
            _hostWindow = null;
        }
    }

    private void OnSequenceFullscreenChanged(bool fullscreen) => FitEditor();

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

    private void OnAxisCardMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { Tag: AxisSequenceViewModel axis })
        {
            axis.SelectCommand.Execute(null);
            FitEditor();
        }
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