using System.ComponentModel;
using IndustrialAutomation.Application.Models;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// 錯誤處理後的用戶選擇
/// </summary>
public enum ErrorAction
{
    /// <summary>重試：再次執行失敗的動作</summary>
    Retry,
    /// <summary>跳過：跳過此步驟，繼續下一步</summary>
    Skip,
    /// <summary>停止：停止整個流程</summary>
    Stop
}

/// <summary>
/// 錯誤處理服務介面
///
/// 流程：發生錯誤 → 開啟警報 → 顯示錯誤 → 用戶選擇(重試/跳過/停止) → 關閉警報 → 回傳選擇
/// </summary>
public interface IErrorHandlerService : INotifyPropertyChanged
{
    /// <summary>
    /// 處理錯誤：開啟警報 + 顯示錯誤 + 等待用戶選擇
    /// 此方法會阻塞直到操作員選擇「重試」「跳過」或「停止」
    /// </summary>
    /// <param name="code">錯誤代碼</param>
    /// <param name="ct">取消令牌</param>
    /// <returns>用戶選擇的動作</returns>
    Task<ErrorAction> HandleErrorAsync(ErrorCode code, CancellationToken ct);

    /// <summary>
    /// 設定用戶選擇的動作（UI 呼叫）
    /// </summary>
    /// <param name="action">用戶選擇</param>
    void SetErrorAction(ErrorAction action);

    /// <summary>
    /// 操作員按下復歸鈕（UI 呼叫）- 等同於 SetErrorAction(ErrorAction.Retry)
    /// </summary>
    [Obsolete("請使用 SetErrorAction(ErrorAction.Retry)")]
    void AcknowledgeError();

    /// <summary>
    /// 關閉警報輸出（紅燈+蜂鳴器）
    /// UI 確認錯誤視窗後呼叫
    /// </summary>
    Task ClearAlarmAsync();

    /// <summary>
    /// 當前是否有錯誤（UI 綁定用）
    /// </summary>
    bool HasError { get; }

    /// <summary>
    /// 當前錯誤代碼（UI 綁定用）
    /// </summary>
    ErrorCode? CurrentErrorCode { get; }

    /// <summary>
    /// 當前錯誤訊息（UI 綁定用）
    /// </summary>
    string CurrentErrorMessage { get; }

    /// <summary>
    /// 當前錯誤處理建議（UI 綁定用）
    /// </summary>
    string CurrentErrorSolution { get; }

    /// <summary>
    /// 錯誤狀態變更事件（UI 綁定用）
    /// </summary>
    event EventHandler<ErrorStateChangedEventArgs>? ErrorStateChanged;
}

/// <summary>
/// 錯誤狀態變更事件參數
/// </summary>
public class ErrorStateChangedEventArgs : EventArgs
{
    /// <summary>是否有錯誤</summary>
    public bool HasError { get; init; }

    /// <summary>錯誤代碼</summary>
    public ErrorCode? ErrorCode { get; init; }

    /// <summary>錯誤訊息</summary>
    public string? Message { get; init; }

    /// <summary>處理建議</summary>
    public string? Solution { get; init; }
}
