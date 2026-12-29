using System.Collections.Specialized;
using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Threading;
using Fins.AvaloniaApp.Infrastructure.Logging;
using Fins.AvaloniaApp.Infrastructure.Theme;
using Fins.AvaloniaApp.ViewModels;

namespace Fins.AvaloniaApp.Views.Pages;

public partial class LogPage : UserControl
{
    private MainViewModel? _vm;

    public LogPage()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => AttachViewModel();
        AttachedToVisualTree += (_, _) =>
        {
            ThemeManager.ThemeChanged -= OnThemeChanged;
            ThemeManager.ThemeChanged += OnThemeChanged;
            RebuildLogs(scrollToEnd: true);
        };
        DetachedFromVisualTree += (_, _) => ThemeManager.ThemeChanged -= OnThemeChanged;
    }

    private void AttachViewModel()
    {
        DetachViewModel();
        _vm = DataContext as MainViewModel;
        if (_vm is not null)
        {
            _vm.VisibleLogs.CollectionChanged += OnVisibleLogsChanged;
            _vm.PropertyChanged += OnVmPropertyChanged;
        }

        RebuildLogs(scrollToEnd: true);
    }

    private void DetachViewModel()
    {
        if (_vm is not null)
        {
            _vm.VisibleLogs.CollectionChanged -= OnVisibleLogsChanged;
            _vm.PropertyChanged -= OnVmPropertyChanged;
            _vm = null;
        }
    }

    private void OnVisibleLogsChanged(object? sender, NotifyCollectionChangedEventArgs e) => RebuildLogs(scrollToEnd: true);

    private void OnVmPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.LogKeyword))
        {
            RebuildLogs(scrollToEnd: true);
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e) => RebuildLogs(scrollToEnd: true);

    /// <summary>
    /// 重建日志列表：按日志等级着色（DEBUG 灰 / INFO 浅 / WARN 黄 / ERROR 红），
    /// 命中关键字（不区分大小写）的文字换色并加底色高亮；最新日志在底部并自动滚动。
    /// </summary>
    private void RebuildLogs(bool scrollToEnd)
    {
        if (_vm is null)
        {
            return;
        }

        string keyword = (_vm.LogKeyword ?? string.Empty).Trim();
        var items = new List<Control>(_vm.VisibleLogs.Count);
        foreach (LogEntry entry in _vm.VisibleLogs)
        {
            items.Add(CreateLogLine(entry, keyword));
        }

        LogPanel.Children.Clear();
        foreach (var control in items)
        {
            LogPanel.Children.Add(control);
        }

        if (scrollToEnd)
        {
            Dispatcher.UIThread.Post(() => LogScroll.ScrollToEnd(), DispatcherPriority.Background);
        }
    }

    private static TextBlock CreateLogLine(LogEntry entry, string keyword)
    {
        string levelKey = entry.Level switch
        {
            AppLogLevel.Debug => "Brush.LogDebug",
            AppLogLevel.Info => "Brush.LogInfo",
            AppLogLevel.Warn => "Brush.LogWarn",
            AppLogLevel.Error => "Brush.LogError",
            _ => "Brush.LogInfo"
        };
        IBrush foreground = ThemeManager.GetBrush(levelKey);
        string text = entry.DisplayText;

        var block = new TextBlock
        {
            FontFamily = new FontFamily("Consolas,DejaVu Sans Mono,monospace"),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = foreground,
            LineHeight = 19
        };

        if (keyword.Length == 0)
        {
            block.Text = text;
            return block;
        }

        IBrush highlightBg = ThemeManager.GetBrush("Brush.LogHighlightBg");
        IBrush highlightFg = ThemeManager.GetBrush("Brush.LogHighlightFg");
        int index = 0;
        while (index < text.Length)
        {
            int found = text.IndexOf(keyword, index, StringComparison.OrdinalIgnoreCase);
            if (found < 0)
            {
                AddRun(block, text[index..], foreground, null);
                break;
            }

            if (found > index)
            {
                AddRun(block, text[index..found], foreground, null);
            }

            AddRun(block, text.Substring(found, keyword.Length), highlightFg, highlightBg);
            index = found + keyword.Length;
        }

        return block;
    }

    private static void AddRun(TextBlock block, string text, IBrush foreground, IBrush? background)
    {
        var run = new Run
        {
            Text = text,
            Foreground = foreground,
            Background = background
        };
        block.Inlines!.Add(run);
    }
}