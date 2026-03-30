using System.Threading;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Models;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// 視覺服務介面（Eye-in-Hand 模式）
/// 整合 LabVIEW TCP 通訊 + 像素→手臂座標轉換
/// LabVIEW 回傳像素座標，C# 負責轉換為手臂 mm 補償值
/// </summary>
public interface IVisionService
{
    bool IsConnected { get; }

    /// <summary>校正是否完成</summary>
    bool IsCalibrated { get; }

    /// <summary>連線 LabVIEW TCP Server</summary>
    Task<bool> ConnectAsync(string ip = "127.0.0.1", int port = 9999);

    /// <summary>斷線</summary>
    Task DisconnectAsync();

    /// <summary>
    /// 單次拍照查詢
    /// 送出 RobotVision,$ 取得像素座標 + OK/NG
    /// </summary>
    Task<VisionResult?> QueryOnceAsync(CancellationToken ct = default);

    /// <summary>
    /// 校正 0°：拍照記錄基準像素位置
    /// </summary>
    Task<VisionResult?> Calibrate0Async(CancellationToken ct = default);

    /// <summary>
    /// 校正 90°：拍照記錄 90° 像素位置，自動計算 mm/pixel
    /// </summary>
    Task<(bool Success, string Message)> Calibrate90Async(CancellationToken ct = default);

    /// <summary>
    /// 像素座標轉換為手臂 mm 補償值
    /// </summary>
    (double dX, double dY, double dU) ConvertToRobot(double pixelX, double pixelY, double angle);

    /// <summary>
    /// 載入校正檔
    /// </summary>
    bool LoadCalibration(string? path = null);
}
