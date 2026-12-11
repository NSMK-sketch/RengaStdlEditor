using System.Globalization;
using Avalonia.Data.Converters;

namespace RengaStdlEditor.Converters;

/// <summary>
/// NumericUpDown в Avalonia хранит decimal, а координаты фигур — double.
/// </summary>
public sealed class DoubleToDecimalConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is double number ? (decimal)number : null;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is decimal number ? (double)number : 0d;
}
