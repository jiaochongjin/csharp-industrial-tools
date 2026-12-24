using System.Globalization;
using System.Windows.Data;

namespace SinsegyeRteManager.Converters;

/// <summary>布尔取反，用于“忙碌时禁用输入”等场景。</summary>
public sealed class InverseBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b && !b;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is bool b && !b;
}
