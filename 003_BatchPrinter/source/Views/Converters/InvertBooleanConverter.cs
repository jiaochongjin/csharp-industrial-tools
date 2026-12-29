using System.Globalization;
using System.Windows.Data;

namespace BatchPrinter.Views.Converters;

/// <summary>布尔取反转换器（单选“纵向”绑定 Landscape 的反值）。</summary>
public sealed class InvertBooleanConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : value;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : value;
}