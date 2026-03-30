using System.ComponentModel;
using System.Runtime.CompilerServices;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.Models;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.Services;

/// <summary>
/// 電池組裝機 錯誤處理服務
///
/// 流程：
/// 1. 發生錯誤 → HandleErrorAsync(code)
/// 2. 開啟警報（紅燈+蜂鳴器）
/// 3. UI 顯示錯誤代碼 + 訊息 + 處理建議（跳出 MessageBox）
/// 4. 操作員選擇：重試 / 跳過 / 停止
/// 5. 關閉警報 → 回傳用戶選擇
///
/// 安全原則：
/// - 不自動清除 PLC 輸出（避免氣缸突然動作）
/// - 不自動移動 Robot（避免撞機）
/// - 保持當前狀態，讓操作員手動處理
/// </summary>
public class ErrorHandlerService : IErrorHandlerService
{
    private readonly ILogger<ErrorHandlerService> _logger;
    private readonly IPlcIoService? _ioService;
    private TaskCompletionSource<ErrorAction>? _actionSignal;

    // ===== 警報 IO 定義（對應 EM5100）=====
    // 根據 IoControlPageViewModel 的 OutputButtons 定義：
    // OUT1 = EM5100 bit0 = 蜂鳴器(主機)
    // OUT2 = EM5100 bit1 = 紅燈(主機)
    private const int OUT_蜂鳴器 = 1;    // OUT1: 蜂鳴器(主機)
    private const int OUT_紅燈 = 2;      // OUT2: 紅燈(主機)

    public event PropertyChangedEventHandler? PropertyChanged;
    public event EventHandler<ErrorStateChangedEventArgs>? ErrorStateChanged;

    // ===== 屬性 =====

    private bool _hasError;
    public bool HasError
    {
        get => _hasError;
        private set
        {
            if (_hasError != value)
            {
                _hasError = value;
                OnPropertyChanged();
            }
        }
    }

    private ErrorCode? _currentErrorCode;
    public ErrorCode? CurrentErrorCode
    {
        get => _currentErrorCode;
        private set
        {
            if (_currentErrorCode != value)
            {
                _currentErrorCode = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CurrentErrorMessage));
                OnPropertyChanged(nameof(CurrentErrorSolution));
            }
        }
    }

    public string CurrentErrorMessage => CurrentErrorCode.HasValue
        ? ErrorCodeMap.Get(CurrentErrorCode.Value).Message
        : string.Empty;

    public string CurrentErrorSolution => CurrentErrorCode.HasValue
        ? ErrorCodeMap.Get(CurrentErrorCode.Value).Solution
        : string.Empty;

    // ===== 建構子 =====

    public ErrorHandlerService(
        ILogger<ErrorHandlerService> logger,
        IPlcIoService? ioService = null)
    {
        _logger = logger;
        _ioService = ioService;
    }

    // ===== 主要方法 =====

    /// <summary>
    /// 處理錯誤：開啟警報 + 顯示錯誤 + 等待用戶選擇
    /// </summary>
    /// <returns>用戶選擇的動作（重試/跳過/停止）</returns>
    public async Task<ErrorAction> HandleErrorAsync(ErrorCode code, CancellationToken ct)
    {
        var info = ErrorCodeMap.Get(code);

        // 1. 設定錯誤狀態
        HasError = true;
        CurrentErrorCode = code;
        _actionSignal = new TaskCompletionSource<ErrorAction>();

        // 2. 記錄 Log
        _logger.LogError("[{Code}] {Message} - 建議: {Solution}",
            code, info.Message, info.Solution);

        // 3. 開啟警報（紅燈+蜂鳴器）
        await SetAlarmOutputAsync(true);

        // 4. 發送事件通知 UI（UI 會跳出 MessageBox）
        ErrorStateChanged?.Invoke(this, new ErrorStateChangedEventArgs
        {
            HasError = true,
            ErrorCode = code,
            Message = info.Message,
            Solution = info.Solution
        });

        // 5. 等待操作員選擇（阻塞主流程）
        ErrorAction selectedAction = ErrorAction.Stop; // 預設停止
        try
        {
            selectedAction = await _actionSignal.Task.WaitAsync(ct);
            _logger.LogInformation("[{Code}] 操作員選擇: {Action}", code, selectedAction);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[{Code}] 等待選擇被取消，視為停止", code);
            selectedAction = ErrorAction.Stop;
        }

        // 6. 清除錯誤狀態
        HasError = false;
        CurrentErrorCode = null;

        // 7. 發送事件通知 UI
        ErrorStateChanged?.Invoke(this, new ErrorStateChangedEventArgs
        {
            HasError = false,
            ErrorCode = null,
            Message = null,
            Solution = null
        });

        return selectedAction;
    }

    /// <summary>
    /// 設定用戶選擇的動作（UI 呼叫）
    /// </summary>
    public void SetErrorAction(ErrorAction action)
    {
        if (_actionSignal != null && !_actionSignal.Task.IsCompleted)
        {
            _logger.LogInformation("操作員選擇: {Action}", action);
            _actionSignal.TrySetResult(action);
        }
    }

    /// <summary>
    /// 操作員按下復歸鈕（UI 呼叫）- 等同於選擇「重試」
    /// </summary>
    [Obsolete("請使用 SetErrorAction(ErrorAction.Retry)")]
    public void AcknowledgeError()
    {
        SetErrorAction(ErrorAction.Retry);
    }

    // ===== 警報控制 =====

    /// <summary>
    /// 開啟/關閉警報輸出（紅燈+蜂鳴器）
    /// </summary>
    private async Task SetAlarmOutputAsync(bool on)
    {
        if (_ioService == null)
        {
            _logger.LogWarning("[警報] IPlcIoService 未注入，無法控制紅燈和蜂鳴器");
            return;
        }

        try
        {
            var result1 = await _ioService.SetOutputAsync(OUT_紅燈, on);
            var result2 = await _ioService.SetOutputAsync(OUT_蜂鳴器, on);
            _logger.LogInformation("[警報] 紅燈(OUT2)={On1}, 蜂鳴器(OUT1)={On2}",
                result1 ? (on ? "ON" : "OFF") : "失敗",
                result2 ? (on ? "ON" : "OFF") : "失敗");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[警報] 設定警報輸出失敗");
        }
    }

    /// <summary>
    /// 關閉警報（UI 確認錯誤視窗後呼叫）
    /// </summary>
    public async Task ClearAlarmAsync()
    {
        await SetAlarmOutputAsync(false);
        _logger.LogInformation("[警報] 已關閉紅燈和蜂鳴器");
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
