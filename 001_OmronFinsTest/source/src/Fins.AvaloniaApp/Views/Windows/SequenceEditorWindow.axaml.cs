using Avalonia.Controls;
using Avalonia.Input;
using Fins.AvaloniaApp.ViewModels;

namespace Fins.AvaloniaApp.Views.Windows;

public partial class SequenceEditorWindow : Window
{
    private bool _isFullscreen;

    public SequenceEditorWindow(AxisSequenceViewModel axis)
    {
        InitializeComponent();
        DataContext = axis;
        Title = $"{axis.Title} - 流程编辑器";
        EditorView.CloseRequested += (_, _) => Close();
        EditorView.FullscreenRequested += (_, _) => ToggleFullscreen();
        KeyDown += OnWindowKeyDown;
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            ToggleFullscreen();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (_isFullscreen)
            {
                ToggleFullscreen();
            }
            else
            {
                Close();
            }

            e.Handled = true;
        }
    }

    private void ToggleFullscreen()
    {
        _isFullscreen = !_isFullscreen;
        if (_isFullscreen)
        {
            WindowDecorations = WindowDecorations.None;
            WindowState = WindowState.FullScreen;
        }
        else
        {
            WindowState = WindowState.Normal;
            WindowDecorations = WindowDecorations.Full;
        }
    }
}
