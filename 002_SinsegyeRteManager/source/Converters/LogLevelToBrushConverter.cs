using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using SinsegyeRteManager.Infrastructure.Logging;

namespace SinsegyeRteManager.Converters;

/// <summary>日志等级 → 前景色：DEBUG 灰 / INFO 浅色 / WARN 黄 / ERROR 红。</summary>
public sealed class LogLevelToBrushConverter : IValueConverter
{
    public static readonly Brush DebugBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x7C, 0x87, 0x98)));
    public static readonly Brush InfoBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xDC, 0xE3, 0xEE)));
    public static readonly Brush WarnBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xF2, 0xC1, 0x4E)));
    public static readonly Brush ErrorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x63)));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        AppLogLevel.Debug => DebugBrush,
        AppLogLevel.Warn => WarnBrush,
        AppLogLevel.Error => ErrorBrush,
        _ => InfoBrush
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;

    private static Brush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }
}