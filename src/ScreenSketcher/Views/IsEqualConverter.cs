using System.Globalization;
using System.Windows.Data;

namespace ScreenSketcher.Views;

/// <summary>
/// Binds a radio button to one value of a property: checked while the property equals the ConverterParameter,
/// and checking the button sets the property to that parameter
/// </summary>
internal sealed class IsEqualConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Equals(value, parameter);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter : Binding.DoNothing;
}
