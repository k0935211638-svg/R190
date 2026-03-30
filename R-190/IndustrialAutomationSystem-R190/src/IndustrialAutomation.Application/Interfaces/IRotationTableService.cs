using System;
using System.Threading;
using System.Threading.Tasks;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// 旋轉台服務介面 — 封裝 Keyence 軸卡 MC function block 控制
/// 透過 PLC EM 暫存器（EM1000-EM3600）控制旋轉台伺服馬達
/// </summary>
public interface IRotationTableService
{
    /// <summary>伺服是否啟用</summary>
    bool IsServoOn { get; }

    /// <summary>目前位置（mm 或 pulse，依 PulsePerMm 設定）</summary>
    double CurrentPosition { get; }

    /// <summary>是否正在移動</summary>
    bool IsMoving { get; }

    /// <summary>是否有錯誤</summary>
    bool HasError { get; }

    /// <summary>啟用伺服</summary>
    Task<bool> ServoOnAsync(CancellationToken ct = default);

    /// <summary>關閉伺服</summary>
    Task<bool> ServoOffAsync(CancellationToken ct = default);

    /// <summary>原點復歸</summary>
    Task<bool> HomeAsync(CancellationToken ct = default);

    /// <summary>絕對定位移動</summary>
    Task<bool> MoveToPositionAsync(double position, double speed, CancellationToken ct = default);

    /// <summary>等待移動完成</summary>
    Task<bool> WaitMoveCompleteAsync(double targetPosition, int timeoutMs = 30000, CancellationToken ct = default);

    /// <summary>JOG 相對移動</summary>
    Task<bool> JogAsync(double distance, double speed = 0, CancellationToken ct = default);

    /// <summary>停止</summary>
    Task<bool> StopAsync(CancellationToken ct = default);

    /// <summary>取得目前位置</summary>
    Task<double> GetPositionAsync(CancellationToken ct = default);

    /// <summary>清除錯誤</summary>
    Task<bool> ClearErrorAsync(CancellationToken ct = default);

    /// <summary>啟動即時輪詢</summary>
    void StartPolling();

    /// <summary>停止即時輪詢</summary>
    Task StopPollingAsync();

    /// <summary>位置變化事件</summary>
    event Action<double>? PositionChanged;

    /// <summary>伺服狀態變化事件</summary>
    event Action<bool>? ServoStateChanged;

    /// <summary>移動完成事件</summary>
    event Action? MoveCompleted;
}
