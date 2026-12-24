using System.Globalization;
using System.Windows.Data;

namespace SinsegyeRteManager.Converters;

/// <summary>
/// 单选按钮绑定用：值等于 ConverterParameter 时返回 true；反向只在 true 时回写参数。
/// </summary>
public sealed class EqualsConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        string.Equals(value?.ToString(), parameter?.ToString(), StringComparison.Ordinal);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is not null ? parameter : Binding.DoNothing;
}