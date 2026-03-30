using IndustrialAutomation.Application.Models;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// R-190 Robot 站服務介面（RC 函數呼叫模式）
/// 透過 TCP 發送函數名稱給 RC，RC 執行完整動作序列後回傳結果
///
/// R-190 氣嘴組裝動作（RC 函數）：
/// - GetCG_XYU：視覺引導取氣嘴（修改：取料後直上，不斜上）
/// - Put_Rose：放氣嘴到分度盤工位一（新增）
/// - Get_Put_Deke：取產品+組裝到載板（新增，15步CY夾爪動作）
/// </summary>
public interface IRobotStationService
{
    // ===== 通用方法 =====

    /// <summary>
    /// 執行 RC 函數（通用）
    /// </summary>
    Task<RobotResult> ExecuteFunctionAsync(
        string functionName,
        int timeoutMs = 30000,
        CancellationToken ct = default);

    // ===== 輔助方法 =====

    /// <summary>
    /// Robot 回 Home
    /// </summary>
    Task<RobotResult> GoHomeAsync(CancellationToken ct = default);

    /// <summary>
    /// 檢查 Robot 連線狀態
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// 檢查 Robot 連線狀態（非同步）
    /// </summary>
    Task<bool> IsConnectedAsync(CancellationToken ct = default);

    /// <summary>
    /// 連線到 Robot Controller
    /// </summary>
    Task<bool> ConnectAsync(CancellationToken ct = default);

    /// <summary>
    /// 斷開連線
    /// </summary>
    Task DisconnectAsync(CancellationToken ct = default);

    // ===== 視覺取料（Eye-in-Hand）=====

    /// <summary>
    /// 手臂移動到拍照位 UpVision (P112)
    /// RC Command: UpVision
    /// </summary>
    Task<RobotResult> GoToVisionAsync(CancellationToken ct = default);

    /// <summary>
    /// 視覺引導取氣嘴（基準點 GetCG0 + 補償值）
    /// RC Command: GetCG_XYU,{dX},{dY},{dU}
    /// 修改：取料後直上安全高度，不斜上
    /// </summary>
    Task<RobotResult> GetCG_XYUAsync(double dX, double dY, double dU, CancellationToken ct = default);

    // ===== R-190 氣嘴組裝專用（RC 函數命令模式）=====

    /// <summary>
    /// 放氣嘴到分度盤工位一（完整動作序列由 RC 執行）
    /// RC Command: Put_Rose
    /// 動作：home1 → PutCG0上方 → 直下PutCG0 → 真空破放料 → 直上 → home1
    /// 注意：夾爪 IO 由 RC 控制，非 PLC
    /// </summary>
    Task<RobotResult> PutRoseAsync(CancellationToken ct = default);

    /// <summary>
    /// 取產品+組裝到載板（完整動作序列由 RC 執行，15步）
    /// RC Command: Get_Put_Deke
    /// 動作：home1 → GetDeke → CY夾取 → Magic0→1→2 → CY推出 → PutDeke → CY放料 → Magic2→1 → home1
    /// 注意：CY 夾爪 IO 由 RC 控制，非 PLC
    /// </summary>
    Task<RobotResult> GetPutDekeAsync(CancellationToken ct = default);
}

/// <summary>
/// Robot 執行結果
/// </summary>
public record RobotResult
{
    /// <summary>是否成功</summary>
    public bool Success { get; init; }

    /// <summary>錯誤代碼（失敗時）</summary>
    public ErrorCode? ErrorCode { get; init; }

    /// <summary>RC 回傳的原始字串</summary>
    public string RawResponse { get; init; } = string.Empty;

    /// <summary>建立成功結果</summary>
    public static RobotResult Ok() => new() { Success = true };

    /// <summary>建立失敗結果</summary>
    public static RobotResult Fail(ErrorCode code, string raw = "") => new()
    {
        Success = false,
        ErrorCode = code,
        RawResponse = raw
    };

    /// <summary>
    /// 從 RC 回傳字串解析結果
    /// 格式：FunctionName,Result（Result = 1 成功, 0 失敗）
    /// </summary>
    public static RobotResult Parse(string response)
    {
        if (string.IsNullOrWhiteSpace(response))
            return Fail(Models.ErrorCode.E9004, "Empty response");

        var parts = response.Split(',');
        if (parts.Length >= 2)
        {
            if (parts[1].Trim() == "1")
                return Ok();
            else
                return Fail(Models.ErrorCode.E5001, response);
        }

        if (response.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))
            return Ok();

        if (response.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
        {
            var codeStr = response.Substring(6).Trim();
            if (Enum.TryParse<ErrorCode>(codeStr, out var code))
                return Fail(code, response);
        }

        return Fail(Models.ErrorCode.E5001, response);
    }
}
