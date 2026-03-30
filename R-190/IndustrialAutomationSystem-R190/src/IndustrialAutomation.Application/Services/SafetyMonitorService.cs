using System;
using System.Threading;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.Services;

/// <summary>
/// 安全監控服務 - UL 認證要求的安全聯鎖機制
/// 監控 IN4（門檢信號），若門打開立即執行緊急停止
/// </summary>
public class SafetyMonitorService
{
    private readonly ILogger<SafetyMonitorService> _logger;
    private readonly IPlcController _plcController;
    private readonly IEpsonRobotController _robotController;

    private CancellationTokenSource? _monitorCts;
    private Task? _monitorTask;
    private bool _isMonitoring = false;
    private bool _lastDoorState = true; // true = 門關閉(ON), false = 門打開(OFF)

    // 安全狀態變更事件
    public event EventHandler<SafetyStateChangedEventArgs>? SafetyStateChanged;
    public event EventHandler<SafetyEmergencyStopEventArgs>? EmergencyStopTriggered;

    // 配置參數
    public int MonitorIntervalMs { get; set; } = 50; // 監控間隔 50ms（符合 UL 即時性要求）
    // TODO: 24BJ8 安全信號 IO 地址待定義
    // public int DoorSignalInputAddress { get; set; } = 3; // R-100: IN4 = 實際 IN3
    // public int SafetyModuleOutputBit { get; set; } = 16; // R-100: OUT17 = 實際 OUT16
    // public int RedLightOutputBit { get; set; } = 1; // R-100: OUT2 = 紅燈
    // public int YellowLightOutputBit { get; set; } = 3; // R-100: OUT4 = 黃燈
    // public int GreenLightOutputBit { get; set; } = 2; // R-100: OUT3 = 綠燈
    // public int BuzzerOutputBit { get; set; } = 0; // R-100: OUT1 = 蜂鳴器
    public int DoorSignalInputAddress { get; set; } = 0; // TODO: 24BJ8 門檢信號地址
    public int SafetyModuleOutputBit { get; set; } = 0; // TODO: 24BJ8 安全模組輸出地址
    public int RedLightOutputBit { get; set; } = 0; // TODO: 24BJ8 紅燈輸出地址
    public int YellowLightOutputBit { get; set; } = 0; // TODO: 24BJ8 黃燈輸出地址
    public int GreenLightOutputBit { get; set; } = 0; // TODO: 24BJ8 綠燈輸出地址
    public int BuzzerOutputBit { get; set; } = 0; // TODO: 24BJ8 蜂鳴器輸出地址

    public bool IsMonitoring => _isMonitoring;
    public SafetyState CurrentState { get; private set; } = SafetyState.Idle;

    public SafetyMonitorService(
        ILogger<SafetyMonitorService> logger,
        IPlcController plcController,
        IEpsonRobotController robotController)
    {
        _logger = logger;
        _plcController = plcController;
        _robotController = robotController;
    }

    /// <summary>
    /// 啟動安全監控
    /// </summary>
    public async Task StartMonitoringAsync()
    {
        if (_isMonitoring)
        {
            _logger.LogWarning("安全監控已在執行中");
            return;
        }

        _logger.LogInformation("啟動安全監控服務 - 監控 IN4 門檢信號");

        _monitorCts = new CancellationTokenSource();
        _isMonitoring = true;

        // 初始化燈號：黃燈ON（待機）
        await SetStandbyLightsAsync();

        _monitorTask = Task.Run(async () => await MonitorLoopAsync(_monitorCts.Token));

        OnSafetyStateChanged(SafetyState.Standby, "安全監控已啟動");
    }

    /// <summary>
    /// 停止安全監控
    /// </summary>
    public async Task StopMonitoringAsync()
    {
        if (!_isMonitoring)
        {
            return;
        }

        _logger.LogInformation("停止安全監控服務");

        _isMonitoring = false;
        _monitorCts?.Cancel();

        if (_monitorTask != null)
        {
            try
            {
                await _monitorTask;
            }
            catch (OperationCanceledException)
            {
                // 正常取消
            }
        }

        _monitorCts?.Dispose();
        _monitorCts = null;
        _monitorTask = null;

        // 恢復待機燈號
        await SetStandbyLightsAsync();

        OnSafetyStateChanged(SafetyState.Idle, "安全監控已停止");
    }

    /// <summary>
    /// 設定為運行狀態（綠燈）
    /// </summary>
    public async Task SetRunningStateAsync()
    {
        CurrentState = SafetyState.Running;
        await SetRunningLightsAsync();
        OnSafetyStateChanged(SafetyState.Running, "流程執行中 - 門已關閉");
    }

    /// <summary>
    /// 手動復位（從緊急停止狀態恢復）
    /// </summary>
    public async Task<bool> ManualResetAsync()
    {
        _logger.LogInformation("執行手動復位");

        try
        {
            // 檢查門是否已關閉
            var doorState = await ReadDoorStateAsync();
            if (!doorState)
            {
                _logger.LogWarning("復位失敗：門仍然打開，請先關閉安全門");
                OnSafetyStateChanged(SafetyState.Error, "復位失敗：門仍然打開");
                return false;
            }

            // 關閉警報
            await TurnOffAlarmAsync();

            // 恢復待機狀態
            CurrentState = SafetyState.Standby;
            await SetStandbyLightsAsync();

            _logger.LogInformation("手動復位完成 - 系統已恢復待機狀態");
            OnSafetyStateChanged(SafetyState.Standby, "手動復位完成");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "手動復位時發生異常");
            return false;
        }
    }

    /// <summary>
    /// 監控迴圈
    /// </summary>
    private async Task MonitorLoopAsync(CancellationToken ct)
    {
        _logger.LogInformation("安全監控迴圈已啟動 - 每 {Interval}ms 檢查 IN4", MonitorIntervalMs);

        while (!ct.IsCancellationRequested)
        {
            try
            {
                // 讀取門檢信號 IN4（實際 IN3）
                bool currentDoorState = await ReadDoorStateAsync();

                // 檢測狀態變化
                if (currentDoorState != _lastDoorState)
                {
                    _logger.LogWarning("門檢信號狀態變化: {Old} -> {New}",
                        _lastDoorState ? "關閉(ON)" : "打開(OFF)",
                        currentDoorState ? "關閉(ON)" : "打開(OFF)");

                    if (!currentDoorState)
                    {
                        // 門被打開！觸發緊急停止
                        await TriggerEmergencyStopAsync();
                    }

                    _lastDoorState = currentDoorState;
                }

                await Task.Delay(MonitorIntervalMs, ct);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "安全監控迴圈發生異常");
                await Task.Delay(1000, ct); // 發生錯誤時延遲1秒再重試
            }
        }

        _logger.LogInformation("安全監控迴圈已結束");
    }

    /// <summary>
    /// 讀取門檢信號狀態
    /// </summary>
    private async Task<bool> ReadDoorStateAsync()
    {
        try
        {
            var result = await _plcController.ReadDIAsync(DoorSignalInputAddress);
            if (result.IsSuccess)
            {
                return result.Data; // true = 門關閉(ON), false = 門打開(OFF)
            }
            else
            {
                _logger.LogWarning("讀取門檢信號失敗: {Message}", result.Message);
                // 讀取失敗時保守處理，視為門打開
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取門檢信號 IN{Address} 失敗", DoorSignalInputAddress);
            // 讀取失敗時保守處理，視為門打開
            return false;
        }
    }

    /// <summary>
    /// 觸發緊急停止
    /// </summary>
    private async Task TriggerEmergencyStopAsync()
    {
        _logger.LogCritical("🚨 緊急停止觸發！門檢信號 IN4 = OFF（門已打開）");

        CurrentState = SafetyState.EmergencyStop;

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            // 1. 立即關閉安全模組 OUT17（實際 OUT16，EM5101 bit0）
            _logger.LogWarning("關閉安全模組 OUT17");
            var result = await _plcController.WriteDOAsync(SafetyModuleOutputBit, false);
            if (!result.IsSuccess)
            {
                _logger.LogError("關閉安全模組失敗: {Message}", result.Message);
            }

            // 2. 停止機器人手臂（發送緊急停止命令）
            _logger.LogWarning("停止機器人手臂");
            try
            {
                // 使用 MotorOff 停止馬達
                var motorResult = await _robotController.MotorOffAsync();
                if (!motorResult.IsSuccess)
                {
                    _logger.LogError("停止機器人馬達失敗: {Message}", motorResult.Message);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "停止機器人手臂時發生異常");
            }

            // 3. 開啟紅燈 + 蜂鳴器
            _logger.LogWarning("開啟紅燈 + 蜂鳴器");
            await SetEmergencyStopLightsAsync();

            stopwatch.Stop();

            _logger.LogCritical("緊急停止完成 - 耗時 {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);

            OnSafetyStateChanged(SafetyState.EmergencyStop, "緊急停止：門已打開");
            OnEmergencyStopTriggered($"門檢信號 IN4 = OFF，執行緊急停止（耗時 {stopwatch.ElapsedMilliseconds}ms）");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "執行緊急停止時發生異常");
            OnSafetyStateChanged(SafetyState.Error, $"緊急停止異常: {ex.Message}");
        }
    }

    /// <summary>
    /// 設定待機燈號：黃燈 ON
    /// </summary>
    private async Task SetStandbyLightsAsync()
    {
        try
        {
            _ = await _plcController.WriteDOAsync(GreenLightOutputBit, false); // 綠燈 OFF
            _ = await _plcController.WriteDOAsync(YellowLightOutputBit, true);  // 黃燈 ON
            _ = await _plcController.WriteDOAsync(RedLightOutputBit, false);    // 紅燈 OFF
            _ = await _plcController.WriteDOAsync(BuzzerOutputBit, false);      // 蜂鳴器 OFF
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設定待機燈號時發生異常");
        }
    }

    /// <summary>
    /// 設定運行燈號：綠燈 ON
    /// </summary>
    private async Task SetRunningLightsAsync()
    {
        try
        {
            _ = await _plcController.WriteDOAsync(GreenLightOutputBit, true);   // 綠燈 ON
            _ = await _plcController.WriteDOAsync(YellowLightOutputBit, false); // 黃燈 OFF
            _ = await _plcController.WriteDOAsync(RedLightOutputBit, false);    // 紅燈 OFF
            _ = await _plcController.WriteDOAsync(BuzzerOutputBit, false);      // 蜂鳴器 OFF
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設定運行燈號時發生異常");
        }
    }

    /// <summary>
    /// 設定緊急停止燈號：紅燈 ON + 蜂鳴器 ON
    /// </summary>
    private async Task SetEmergencyStopLightsAsync()
    {
        try
        {
            _ = await _plcController.WriteDOAsync(GreenLightOutputBit, false); // 綠燈 OFF
            _ = await _plcController.WriteDOAsync(YellowLightOutputBit, false); // 黃燈 OFF
            _ = await _plcController.WriteDOAsync(RedLightOutputBit, true);     // 紅燈 ON
            _ = await _plcController.WriteDOAsync(BuzzerOutputBit, true);       // 蜂鳴器 ON
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設定緊急停止燈號時發生異常");
        }
    }

    /// <summary>
    /// 關閉警報
    /// </summary>
    private async Task TurnOffAlarmAsync()
    {
        try
        {
            _ = await _plcController.WriteDOAsync(BuzzerOutputBit, false); // 蜂鳴器 OFF
            _ = await _plcController.WriteDOAsync(RedLightOutputBit, false); // 紅燈 OFF
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "關閉警報時發生異常");
        }
    }

    private void OnSafetyStateChanged(SafetyState newState, string message)
    {
        SafetyStateChanged?.Invoke(this, new SafetyStateChangedEventArgs
        {
            State = newState,
            Message = message,
            Timestamp = DateTime.Now
        });
    }

    private void OnEmergencyStopTriggered(string reason)
    {
        EmergencyStopTriggered?.Invoke(this, new SafetyEmergencyStopEventArgs
        {
            Reason = reason,
            Timestamp = DateTime.Now
        });
    }
}

/// <summary>
/// 安全狀態
/// </summary>
public enum SafetyState
{
    Idle,           // 閒置
    Standby,        // 待機（黃燈）
    Running,        // 運行中（綠燈）
    EmergencyStop,  // 緊急停止（紅燈+蜂鳴器）
    Error           // 錯誤
}

/// <summary>
/// 安全狀態變更事件參數
/// </summary>
public class SafetyStateChangedEventArgs : EventArgs
{
    public SafetyState State { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// 緊急停止事件參數
/// </summary>
public class SafetyEmergencyStopEventArgs : EventArgs
{
    public string Reason { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}
