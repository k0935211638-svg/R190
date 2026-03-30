using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace IndustrialAutomation.Presentation.Converters;

/// <summary>
/// 状态转颜色转换器
/// 用于灯号显示：未连接=灰色，异常=红色，正常/运行=绿色
/// </summary>
public class StatusToColorConverter : IMultiValueConverter
{
    // 颜色定义
    private static readonly SolidColorBrush GrayBrush = new SolidColorBrush(Color.FromRgb(200, 200, 200)); // 灰色（未连接）
    private static readonly SolidColorBrush RedBrush = new SolidColorBrush(Color.FromRgb(220, 53, 69));     // 红色（异常）
    private static readonly SolidColorBrush GreenBrush = new SolidColorBrush(Color.FromRgb(46, 125, 50));   // 绿色（正常）
    private static readonly SolidColorBrush WhiteBrush = new SolidColorBrush(Colors.White);                 // 白色（OFF状态）

    /// <summary>
    /// 转换状态到颜色
    /// values[0]: bool - 灯号状态（true=ON, false=OFF）
    /// values[1]: bool - 是否连接（IsConnected）
    /// values[2]: bool (可选) - 是否为错误状态（用于红色显示）
    /// </summary>
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values == null || values.Length < 2)
            return WhiteBrush;

        // 灯号状态
        bool isOn = values[0] is bool b1 && b1;

        // 连接状态
        bool isConnected = values[1] is bool b2 && b2;

        // 错误状态（可选）
        bool isError = values.Length > 2 && values[2] is bool b3 && b3;

        // 未连接 → 灰色
        if (!isConnected)
            return GrayBrush;

        // 灯号未激活 → 白色（OFF）
        if (!isOn)
            return WhiteBrush;

        // 灯号激活
        // 如果是错误状态 → 红色
        if (isError)
            return RedBrush;

        // 正常激活 → 绿色
        return GreenBrush;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 状态转文字颜色转换器
/// 用于灯号显示：绿色/红色背景=白色文字，灰色/白色背景=黑色文字
/// </summary>
public class StatusToTextColorConverter : IMultiValueConverter
{
    private static readonly SolidColorBrush BlackBrush = new SolidColorBrush(Colors.Black);   // 黑色文字
    private static readonly SolidColorBrush WhiteBrush = new SolidColorBrush(Colors.White);   // 白色文字

    /// <summary>
    /// 转换状态到文字颜色
    /// values[0]: bool - 灯号状态（true=ON, false=OFF）
    /// values[1]: bool - 是否连接（IsConnected）
    /// values[2]: bool (可选) - 是否为错误状态（用于红色显示）
    /// </summary>
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values == null || values.Length < 2)
            return BlackBrush;

        // 灯号状态
        bool isOn = values[0] is bool b1 && b1;

        // 连接状态
        bool isConnected = values[1] is bool b2 && b2;

        // 错误状态（可选）
        bool isError = values.Length > 2 && values[2] is bool b3 && b3;

        // 未连接 → 灰色背景 → 黑色文字
        if (!isConnected)
            return BlackBrush;

        // 灯号未激活 → 白色背景 → 黑色文字
        if (!isOn)
            return BlackBrush;

        // 灯号激活 → 绿色或红色背景 → 白色文字
        return WhiteBrush;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 简单的Bool转颜色转换器（仅用于测试）
/// </summary>
public class BoolToColorConverter : IValueConverter
{
    private static readonly SolidColorBrush GreenBrush = new SolidColorBrush(Color.FromRgb(46, 125, 50));
    private static readonly SolidColorBrush WhiteBrush = new SolidColorBrush(Colors.White);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b && b)
            return GreenBrush;
        return WhiteBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// 字串轉 Brush 轉換器
/// 用於將 Hex 顏色字串（如 "#28A745"）轉換成 SolidColorBrush
/// </summary>
public class StringToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string colorString && !string.IsNullOrEmpty(colorString))
        {
            try
            {
                var color = (Color)ColorConverter.ConvertFromString(colorString);
                return new SolidColorBrush(color);
            }
            catch
            {
                // 轉換失敗，返回預設灰色
                return new SolidColorBrush(Colors.Gray);
            }
        }
        return new SolidColorBrush(Colors.Gray);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
