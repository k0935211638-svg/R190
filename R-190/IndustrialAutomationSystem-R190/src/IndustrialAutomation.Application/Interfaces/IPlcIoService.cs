namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// PLC IO 操作服務介面
/// 提供統一的 IO 讀寫方法，確保自動流程與 IO 頁面使用相同的觸發邏輯
/// </summary>
public interface IPlcIoService
{
    /// <summary>
    /// 設置單個 OUTPUT
    /// </summary>
    /// <param name="outNumber">OUT 編號 (1-128)</param>
    /// <param name="value">ON/OFF</param>
    /// <returns>是否成功</returns>
    Task<bool> SetOutputAsync(int outNumber, bool value);

    /// <summary>
    /// 讀取單個 INPUT 狀態
    /// </summary>
    /// <param name="inNumber">IN 編號 (1-128)</param>
    /// <returns>ON/OFF</returns>
    Task<bool> GetInputAsync(int inNumber);
}
