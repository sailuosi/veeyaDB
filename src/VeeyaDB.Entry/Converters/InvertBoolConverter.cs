using System.Globalization;
using System.Windows.Data;

namespace VeeyaDB.Entry;

/// <summary>布尔取反，供只读绑定等使用。</summary>
public sealed class InvertBoolConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool flag && !flag;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is bool flag && !flag;
}
