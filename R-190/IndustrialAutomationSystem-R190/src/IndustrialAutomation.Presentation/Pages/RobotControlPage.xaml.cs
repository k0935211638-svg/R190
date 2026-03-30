using System;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;

namespace IndustrialAutomation.Presentation.Pages;

public partial class RobotControlPage : UserControl
{
    public RobotControlPage()
    {
        InitializeComponent();
    }
}

public class JogDistanceConverter : IValueConverter
{
    public static readonly JogDistanceConverter Instance = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is double distance && parameter is string paramStr && double.TryParse(paramStr, out double targetDistance))
        {
            return Math.Abs(distance - targetDistance) < 0.1;
        }
        return false;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isChecked && isChecked && parameter is string paramStr && double.TryParse(paramStr, out double distance))
        {
            return distance;
        }
        return Binding.DoNothing;
    }
}