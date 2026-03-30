using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace IndustrialAutomation.Presentation.Converters;

public class MonitoringButtonColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool isMonitoring)
        {
            // 監控中：橙色（暫停），未監控中：綠色（開始）
            return isMonitoring ? "#FF9800" : "#4CAF50";
        }
        return "#4CAF50";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
