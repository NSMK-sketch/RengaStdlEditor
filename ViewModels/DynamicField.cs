using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;

namespace RengaStdlEditor.ViewModels;

public partial class DynamicField : ObservableObject
{
    public DynamicField(string label) => Label = label;

    public string Label { get; }

    [ObservableProperty]
    private string _text = "";
}

public static class DynamicNumber
{
    public static bool TryParse(string? text, out double value)
    {
        var source = text?.Trim();
        if (string.IsNullOrEmpty(source))
        {
            value = 0;
            return false;
        }

        return double.TryParse(source, NumberStyles.Float, CultureInfo.CurrentCulture, out value)
               || double.TryParse(source, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
