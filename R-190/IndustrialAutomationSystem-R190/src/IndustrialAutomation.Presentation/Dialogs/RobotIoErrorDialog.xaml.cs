using System.Collections.Generic;
using System.Windows;

namespace IndustrialAutomation.Presentation.Dialogs;

/// <summary>
/// Robot IO 錯誤對話框
/// </summary>
public partial class RobotIoErrorDialog : Window
{
    /// <summary>
    /// IO 狀態項目（用於 UI 綁定）
    /// </summary>
    public class IoStatusItem
    {
        public string IoNumber { get; set; } = string.Empty;
        public string IoName { get; set; } = string.Empty;
        public bool IsOn { get; set; }
        public string StatusText => IsOn ? "ON" : "OFF";
        public string StatusColor => IsOn ? "#4CAF50" : "#F44336";  // 綠色 / 紅色
    }

    public RobotIoErrorDialog(
        string errorMessage,
        bool in0, bool in1, bool in2, bool in3, bool in4)
    {
        InitializeComponent();

        // 設置錯誤訊息
        ErrorMessageText.Text = errorMessage;

        // 建立 IO 狀態列表
        var ioStatusList = new List<IoStatusItem>
        {
            new IoStatusItem { IoNumber = "IN0", IoName = "夾爪開", IsOn = in0 },
            new IoStatusItem { IoNumber = "IN1", IoName = "夾爪閉", IsOn = in1 },
            new IoStatusItem { IoNumber = "IN2", IoName = "旋轉原位", IsOn = in2 },
            new IoStatusItem { IoNumber = "IN3", IoName = "旋轉到位", IsOn = in3 },
            new IoStatusItem { IoNumber = "IN4", IoName = "有料", IsOn = in4 }
        };

        IoStatusList.ItemsSource = ioStatusList;
    }

    /// <summary>
    /// 復歸按鈕點擊
    /// </summary>
    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;  // 返回 true 表示用戶選擇復歸
        Close();
    }

    /// <summary>
    /// 取消按鈕點擊
    /// </summary>
    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;  // 返回 false 表示用戶取消
        Close();
    }
}
