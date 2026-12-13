using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace SpaceBook.Converters;

/// <summary>Цвет статуса брони для таблиц и календаря.</summary>
public sealed class StatusToBrushConverter : IValueConverter
{
    private static readonly Brush Active = Freeze("#2F6FEB");
    private static readonly Brush Cancelled = Freeze("#9AA6B5");
    private static readonly Brush Completed = Freeze("#2E9E6B");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        (value as string) switch
        {
            "active" => Active,
            "cancelled" => Cancelled,
            "completed" => Completed,
            _ => Brushes.Gray
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static Brush Freeze(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }
}
