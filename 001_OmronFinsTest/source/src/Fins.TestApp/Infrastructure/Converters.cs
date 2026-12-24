using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace Fins.TestApp.Infrastructure;

/// <summary>bool → 画笔（状态灯）。</summary>
public sealed class BoolToBrushConverter : IValueConverter
{
    public Brush TrueBrush { get; set; } = Brushes.LimeGreen;

    public Brush FalseBrush { get; set; } = Brushes.DimGray;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool flag && flag ? TrueBrush : FalseBrush;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>bool → 文本（TRUE/FALSE 或自定义文案）。</summary>
public sealed class BoolToTextConverter : IValueConverter
{
    public string TrueText { get; set; } = "TRUE";

    public string FalseText { get; set; } = "FALSE";

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool flag && flag ? TrueText : FalseText;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>值是否为空 → Visibility（用于空状态提示）。</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is null ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
