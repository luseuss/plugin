using System.Globalization;
using System.Windows.Data;

namespace MR2Hub;

public sealed class GalleryColumnsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double width || !double.IsFinite(width) || width <= 0) return 3;
        return Math.Clamp((int)(width / 267), 1, 3);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public sealed class GalleryPreviewHeightConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is not double width || !double.IsFinite(width) || width <= 0) return 169;
        return width * 9 / 16;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
