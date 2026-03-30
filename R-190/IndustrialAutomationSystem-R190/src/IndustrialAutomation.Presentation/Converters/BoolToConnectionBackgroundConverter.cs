using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace IndustrialAutomation.Presentation.Converters;

public class BoolToConnectionBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isConnected)
        {
            return new SolidColorBrush(isConnected ? Color.FromRgb(76, 175, 80) : Color.FromRgb(158, 158, 158));
        }
        return new SolidColorBrush(Color.FromRgb(158, 158, 158));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}