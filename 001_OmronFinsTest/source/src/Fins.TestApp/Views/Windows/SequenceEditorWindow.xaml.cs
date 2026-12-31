using System.Windows;
using System.Windows.Input;
using Fins.TestApp.ViewModels;

namespace Fins.TestApp.Views.Windows;

public partial class SequenceEditorWindow : Window
{
    private bool _isFullscreen;

    public SequenceEditorWindow(AxisSequenceViewModel axis)
    {
        InitializeComponent();
        DataContext = axis;
        Title = $"{axis.Title} - 流程编辑器";
        KeyDown += OnWindowKeyDown;
    }

    private void OnCloseRequested(object? sender, EventArgs e) => Close();

    private void OnToggleFullscreen(object? sender, EventArgs e) => ToggleFullscreen();

    private void OnWindowKeyDown(object sender, KeyEventArgs e)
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
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
        }
    }
}
