using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Fins.AvaloniaApp.Infrastructure.Logging;

namespace Fins.AvaloniaApp.Infrastructure;

/// <summary>布尔 → 画刷（状态灯等）。</summary>
public sealed class BoolToBrushConverter : IValueConverter
{
    public string TrueBrush { get; set; } = "#30D158";

    public string FalseBrush { get; set; } = "#5A6373";

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        bool b = value is true;
        return new SolidColorBrush(Color.Parse(b ? TrueBrush : FalseBrush));
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>整数等于参数时返回 true（用于页面显隐切换）。</summary>
public sealed class IntEqualsConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int i && parameter is not null && int.TryParse(parameter.ToString(), out int target))
        {
            return i == target;
        }

        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>日志等级 → 文字颜色。</summary>
public sealed class LogLevelToBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        string key = value switch
        {
            AppLogLevel.Debug => "Brush.LogDebug",
            AppLogLevel.Info => "Brush.LogInfo",
            AppLogLevel.Warn => "Brush.LogWarn",
            AppLogLevel.Error => "Brush.LogError",
            _ => "Brush.LogInfo"
        };
        return Theme.ThemeManager.GetBrush(key);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}