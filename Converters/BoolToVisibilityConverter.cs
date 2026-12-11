using System.Globalization;
using Avalonia.Data.Converters;

namespace RengaStdlEditor.Converters;

/// <summary>
/// В Avalonia видимость — это bool (IsVisible), а не перечисление Visibility как в WPF.
/// ConverterParameter = invert переворачивает значение.
/// </summary>
public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Apply(value is true, parameter);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Apply(value is true, parameter);

    private static bool Apply(bool flag, object? parameter)
    {
        if (parameter is string text && text.Equals("invert", StringComparison.OrdinalIgnoreCase))
            return !flag;

        return flag;
    }
}
