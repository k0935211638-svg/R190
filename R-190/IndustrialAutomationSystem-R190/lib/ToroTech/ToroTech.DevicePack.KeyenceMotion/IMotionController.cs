using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Application;
using ToroTech.Core.Domain;

namespace ToroTech.DevicePack.KeyenceMotion;

/// <summary>
/// 軸控制器介面 - 支援 N 軸控制系統
/// 從 IFourAxisController 重構為通用介面
/// </summary>
public interface IMotionController : IDeviceConnection
{
    /// <summary>軸數量</summary>
    int AxisCount { get; }

    /// <summary>PLC 輪詢服務</summary>
    IPlcPollingService? PollingService { get; }

    // ============ Servo 控制 ============

    /// <summary>單軸 Servo ON</summary>
    Task<Result> ServoOnAsync(int axisNumber, CancellationToken ct = default);

    /// <summary>單軸 Servo OFF</summary>
    Task<Result> ServoOffAsync(int axisNumber, CancellationToken ct = default);

    /// <summary>全部軸 Servo ON</summary>
    Task<Result> AllServoOnAsync(CancellationToken ct = default);

    /// <summary>全部軸 Servo OFF</summary>
    Task<Result> AllServoOffAsync(CancellationToken ct = default);

    // ============ 運動控制 ============

    /// <summary>JOG 相對移動</summary>
    Task<Result> JogAsync(int axisNumber, double distance, double speed = 0, CancellationToken ct = default);

    /// <summary>絕對定位移動</summary>
    Task<Result> MoveAbsoluteAsync(int axisNumber, double position, double speed, CancellationToken ct = default);

    /// <summary>等待移動完成</summary>
    Task<bool> WaitMoveCompleteAsync(int axisNumber, double targetPosition, int timeoutMs = 30000, CancellationToken ct = default);

    /// <summary>原點復歸</summary>
    Task<Result> HomeAsync(int axisNumber, CancellationToken ct = default);

    /// <summary>原點復歸 (指定模式)</summary>
    Task<Result> HomeAsync(int axisNumber, int homeMode, CancellationToken ct = default);

    /// <summary>停止單軸</summary>
    Task<Result> StopAsync(int axisNumber, CancellationToken ct = default);

    /// <summary>停止全部軸</summary>
    Task<Result> StopAllAsync(CancellationToken ct = default);

    /// <summary>重設位置</summary>
    Task<Result> ResetPositionAsync(int axisNumber, CancellationToken ct = default);

    // ============ 多軸同步移動 ============

    /// <summary>多軸同步移動</summary>
    Task<Result> MoveMultipleAxesSyncAsync(params (int axisNumber, double position, double speed)[] moves);

    /// <summary>等待多軸移動完成</summary>
    Task<bool> WaitMultipleMoveCompleteAsync(int timeoutMs, params (int axisNumber, double targetPosition)[] waits);

    // ============ 點位移動 ============

    /// <summary>移動到點位 (N軸座標)</summary>
    Task<Result> MoveToPositionAsync(double[] positions, double speed, CancellationToken ct = default);

    // ============ 狀態讀取 ============

    /// <summary>取得單軸位置</summary>
    Task<Result<double>> GetAxisPositionAsync(int axisNumber, CancellationToken ct = default);

    /// <summary>取得單軸狀態</summary>
    Task<Result<AxisStatus>> GetAxisStatusAsync(int axisNumber, CancellationToken ct = default);

    /// <summary>取得全部軸位置</summary>
    Task<Result<Dictionary<int, double>>> GetAllPositionsAsync(CancellationToken ct = default);

    /// <summary>取得全部軸狀態</summary>
    Task<Result<Dictionary<int, AxisStatus>>> GetAllStatusAsync(CancellationToken ct = default);

    // ============ 參數設定 ============

    /// <summary>設定軸參數</summary>
    Task<Result> SetAxisParameterAsync(int axisNumber, AxisParameter parameter, CancellationToken ct = default);

    /// <summary>初始化軸參數</summary>
    Task<Result> InitializeAxisParametersAsync(List<AxisParameter> parameters, CancellationToken ct = default);

    // ============ 錯誤處理 ============

    /// <summary>清除單軸錯誤</summary>
    Task<Result> ClearAxisErrorAsync(int axisNumber, CancellationToken ct = default);

    /// <summary>清除全部軸錯誤</summary>
    Task<Result> ClearAllErrorsAsync(CancellationToken ct = default);

    // ============ 事件 ============

    /// <summary>軸狀態變更事件</summary>
    event EventHandler<AxisStatusChangedEventArgs>? AxisStatusChanged;

    /// <summary>軸位置變更事件</summary>
    event EventHandler<AxisPositionChangedEventArgs>? AxisPositionChanged;
}

/// <summary>
/// PLC 輪詢服務介面
/// </summary>
public interface IPlcPollingService
{
    /// <summary>是否正在輪詢</summary>
    bool IsPolling { get; }

    /// <summary>是否暫停</summary>
    bool IsPaused { get; set; }

    /// <summary>輪詢間隔 (ms)</summary>
    int PollingIntervalMs { get; set; }

    /// <summary>最後更新時間</summary>
    DateTime LastUpdateTime { get; }

    /// <summary>取得軸位置</summary>
    double GetAxisPosition(int axisNumber);

    /// <summary>取得軸是否忙碌</summary>
    bool GetAxisBusy(int axisNumber);

    /// <summary>取得軸 Done 狀態</summary>
    bool GetAxisDone(int axisNumber);

    /// <summary>取得軸是否正在移動</summary>
    bool GetAxisMoving(int axisNumber);

    /// <summary>取得輸入狀態</summary>
    bool GetInput(int inputNumber);

    /// <summary>取得輸出狀態</summary>
    bool GetOutput(int outputNumber);

    /// <summary>檢查軸移動是否完成</summary>
    bool IsAxisMoveComplete(int axisNumber, double targetPosition, double tolerance = 0.5);

    /// <summary>等待軸移動完成</summary>
    Task<bool> WaitAxisMoveCompleteAsync(int axisNumber, double targetPosition, int timeoutMs, double tolerance = 0.5, CancellationToken ct = default);

    /// <summary>狀態更新事件</summary>
    event Action? OnStatusUpdated;

    /// <summary>軸移動完成事件</summary>
    event Action<int>? OnAxisMoveComplete;

    /// <summary>輸入變化事件</summary>
    event Action<int, bool>? OnInputChanged;

    /// <summary>輸出變化事件</summary>
    event Action<int, bool>? OnOutputChanged;

    /// <summary>啟動輪詢</summary>
    void StartPolling();

    /// <summary>停止輪詢</summary>
    void StopPolling();

    /// <summary>停止輪詢（非同步版本，避免 UI 凍結）</summary>
    Task StopPollingAsync();

    /// <summary>在暫停輪詢的狀態下執行操作</summary>
    Task ExecuteWithPausedPollingAsync(Func<Task> action);
}

/// <summary>
/// 軸狀態變更事件參數
/// </summary>
public class AxisStatusChangedEventArgs : EventArgs
{
    public int AxisNumber { get; set; }
    public AxisStatus Status { get; set; } = new();
}

/// <summary>
/// 軸位置變更事件參數
/// </summary>
public class AxisPositionChangedEventArgs : EventArgs
{
    public int AxisNumber { get; set; }
    public double Position { get; set; }
}
