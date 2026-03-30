using System.Collections.Generic;

namespace IndustrialAutomation.Application.Services;

/// <summary>
/// 錯誤代碼服務 - 提供錯誤代碼與訊息的對照
/// </summary>
public static class ErrorCodeService
{
    /// <summary>
    /// 錯誤代碼定義 (代碼, 錯誤訊息, 處理建議)
    /// </summary>
    private static readonly Dictionary<int, (string Message, string Solution)> _errors = new()
    {
        // TODO: 24BJ8 專案錯誤代碼待定義
    };

    /// <summary>
    /// 取得錯誤訊息
    /// </summary>
    /// <param name="code">錯誤代碼</param>
    /// <returns>錯誤訊息</returns>
    public static string GetMessage(int code)
    {
        return _errors.TryGetValue(code, out var error) ? error.Message : $"未知錯誤 ({code})";
    }

    /// <summary>
    /// 取得處理建議
    /// </summary>
    /// <param name="code">錯誤代碼</param>
    /// <returns>處理建議</returns>
    public static string GetSolution(int code)
    {
        return _errors.TryGetValue(code, out var error) ? error.Solution : "請聯繫技術人員";
    }

    /// <summary>
    /// 取得完整錯誤資訊
    /// </summary>
    /// <param name="code">錯誤代碼</param>
    /// <returns>(錯誤訊息, 處理建議)</returns>
    public static (string Message, string Solution) GetError(int code)
    {
        return _errors.TryGetValue(code, out var error) ? error : ($"未知錯誤 ({code})", "請聯繫技術人員");
    }

    /// <summary>
    /// 取得格式化的錯誤訊息（含代碼）
    /// </summary>
    /// <param name="code">錯誤代碼</param>
    /// <returns>格式化訊息，如 "[12135] 頂升氣缸上位 On 超時"</returns>
    public static string GetFormattedMessage(int code)
    {
        return $"[{code}] {GetMessage(code)}";
    }

    /// <summary>
    /// 取得格式化的完整錯誤訊息（含代碼和處理建議）
    /// </summary>
    /// <param name="code">錯誤代碼</param>
    /// <returns>格式化訊息</returns>
    public static string GetFormattedFullMessage(int code)
    {
        var (message, solution) = GetError(code);
        return $"[{code}] {message}\n處理建議: {solution}";
    }

    /// <summary>
    /// 取得格式化的錯誤訊息（含代碼和參數）
    /// </summary>
    /// <param name="code">錯誤代碼</param>
    /// <param name="param">參數（如模組編號）</param>
    /// <returns>格式化訊息</returns>
    public static string GetFormattedMessage(int code, int param)
    {
        var message = GetMessage(code);
        // TODO: 24BJ8 專案特殊處理邏輯待定義
        return $"[{code}] {message}";
    }

    /// <summary>
    /// 根據 Robot IO 錯誤訊息判斷對應的錯誤代碼
    /// </summary>
    /// <param name="errorMessage">RC70 傳回的錯誤訊息</param>
    /// <returns>錯誤代碼</returns>
    public static int GetRobotIoErrorCode(string errorMessage)
    {
        // TODO: 24BJ8 專案 Robot IO 錯誤代碼對照待定義
        return 0;
    }
}
