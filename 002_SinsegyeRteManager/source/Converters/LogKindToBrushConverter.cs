using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using SinsegyeRteManager.Models;

namespace SinsegyeRteManager.Converters;

/// <summary>把日志类型映射成终端配色（深色背景）。</summary>
public sealed class LogKindToBrushConverter : IValueConverter
{
    private static readonly Brush InfoBrush = Freeze("#9AA4B2");
    private static readonly Brush CommandBrush = Freeze("#4FC1FF");
    private static readonly Brush OutputBrush = Freeze("#E6E6E6");
    private static readonly Brush ErrorBrush = Freeze("#FF6B6B");
    private static readonly Brush SuccessBrush = Freeze("#6BD968");
    private static readonly Brush HintBrush = Freeze("#E8C547");

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is LogKind kind
            ? kind switch
            {
                LogKind.Command => CommandBrush,
                LogKind.Output => OutputBrush,
                LogKind.Error => ErrorBrush,
                LogKind.Success => SuccessBrush,
                LogKind.Hint => HintBrush,
                _ => InfoBrush
            }
            : OutputBrush;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        Binding.DoNothing;

    private static Brush Freeze(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}