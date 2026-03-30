using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.Models;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

/// <summary>
/// R-190 Robot 站服務實作（RC 函數命令模式）
/// 透過 TCP 發送指令給 RC (Foreground.prg)，執行完整的動作序列
///
/// R-190 氣嘴組裝動作（RC 函數）：
/// - GetCG_XYU：視覺引導取氣嘴（修改：取料後直上，不斜上）
/// - Put_Rose：放氣嘴到分度盤工位一（新增）
/// - Get_Put_Deke：取產品+組裝到載板（新增，15步CY夾爪動作）
///
/// 注意：夾爪 IO (真空吸/破、CY夾爪) 由 RC 控制，非 PLC
/// </summary>
public class RobotStationService : IRobotStationService
{
    private readonly IRobotActionClient _actionClient;
    private readonly ILogger<RobotStationService> _logger;

    private const int PutRoseTimeoutMs = Timeout.Infinite;      // TODO: 測試完改回 30000
    private const int GetPutDekeTimeoutMs = Timeout.Infinite;  // TODO: 測試完改回 60000
    private const int GoHomeTimeoutMs = Timeout.Infinite;      // TODO: 測試完改回 10000

    public RobotStationService(IRobotActionClient actionClient, ILogger<RobotStationService> logger)
    {
        _actionClient = actionClient;
        _logger = logger;
    }

    public bool IsConnected => _actionClient.IsConnected;

    /// <summary>
    /// 執行 RC 函數
    /// </summary>
    public async Task<RobotResult> ExecuteFunctionAsync(
        string functionName,
        int timeoutMs = 30000,
        CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] 執行函數: {Function}", functionName);

        if (!_actionClient.IsConnected)
        {
            _logger.LogWarning("[Robot] Foreground TCP 未連接");
            return RobotResult.Fail(ErrorCode.E9004, "Robot 通訊斷線");
        }

        try
        {
            var (success, response) = await _actionClient.SendActionAsync(functionName);

            if (success)
            {
                _logger.LogInformation("[Robot] {Function} 執行成功", functionName);
                return RobotResult.Ok();
            }

            var result = RobotResult.Parse(response);
            _logger.LogWarning("[Robot] {Function} 執行結果: {Response}", functionName, response);
            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Robot] {Function} 被取消", functionName);
            return RobotResult.Fail(ErrorCode.E5001, "操作被取消");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Robot] {Function} 發生異常", functionName);
            return RobotResult.Fail(ErrorCode.E5001, ex.Message);
        }
    }

    // ========================================
    // 輔助方法
    // ========================================

    /// <summary>
    /// Robot 回 Home
    /// </summary>
    public async Task<RobotResult> GoHomeAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] 回 Home...");
        return await ExecuteFunctionAsync("GoHome", GoHomeTimeoutMs, ct);
    }

    /// <summary>
    /// 連線到 Robot Controller
    /// </summary>
    public async Task<bool> ConnectAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] 連線...");
        return await _actionClient.ConnectAsync();
    }

    /// <summary>
    /// 斷開連線
    /// </summary>
    public async Task DisconnectAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] 斷開連線...");
        await _actionClient.DisconnectAsync();
    }

    /// <summary>
    /// 檢查 Robot 連線狀態（非同步）
    /// </summary>
    public Task<bool> IsConnectedAsync(CancellationToken ct = default)
    {
        return Task.FromResult(_actionClient.IsConnected);
    }

    // ========================================
    // 視覺取料（Eye-in-Hand）
    // ========================================

    /// <summary>
    /// 手臂移動到拍照位 UpVision (P112)
    /// </summary>
    public async Task<RobotResult> GoToVisionAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] 移動到拍照位 UpVision...");
        return await ExecuteFunctionAsync("UpVision", Timeout.Infinite, ct); // TODO: 測試完改回 30000
    }

    /// <summary>
    /// 視覺引導取氣嘴（基準點 GetCG0 + 補償值）
    /// RC Command: GetCG_XYU,{dX},{dY},{dU}
    /// </summary>
    public async Task<RobotResult> GetCG_XYUAsync(double dX, double dY, double dU, CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] GetCG_XYU dX={DX:F3}, dY={DY:F3}, dU={DU:F3}", dX, dY, dU);

        if (!_actionClient.IsConnected)
        {
            _logger.LogWarning("[Robot] Foreground TCP 未連接");
            return RobotResult.Fail(ErrorCode.E9004, "Robot 通訊斷線");
        }

        try
        {
            var (success, response) = await _actionClient.SendActionAsync(
                "GetCG_XYU", dX.ToString("F3"), dY.ToString("F3"), dU.ToString("F3"));

            if (success)
            {
                _logger.LogInformation("[Robot] GetCG_XYU 成功");
                return RobotResult.Ok();
            }

            _logger.LogWarning("[Robot] GetCG_XYU 失敗: {Response}", response);
            return RobotResult.Parse(response);
        }
        catch (OperationCanceledException)
        {
            return RobotResult.Fail(ErrorCode.E5001, "操作被取消");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Robot] GetCG_XYU 發生異常");
            return RobotResult.Fail(ErrorCode.E5001, ex.Message);
        }
    }

    // ========================================
    // R-190 氣嘴組裝專用（RC 函數命令模式）
    // ========================================

    /// <summary>
    /// 放氣嘴到分度盤工位一
    /// RC Command: Put_Rose
    /// 動作：home1 → PutCG0上方 → 直下PutCG0 → 真空破放料 → 直上 → home1
    /// </summary>
    public async Task<RobotResult> PutRoseAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] 執行 Put_Rose（放氣嘴到工位一）...");
        return await ExecuteFunctionAsync("Put_Rose", PutRoseTimeoutMs, ct);
    }

    /// <summary>
    /// 取產品+組裝到載板（15步）
    /// RC Command: Get_Put_Deke
    /// 動作：home1 → GetDeke → CY夾取 → Magic0→1→2 → PutDeke → CY放料 → Magic2→1 → home1
    /// </summary>
    public async Task<RobotResult> GetPutDekeAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("[Robot] 執行 Get_Put_Deke（取產品+組裝）...");
        return await ExecuteFunctionAsync("Get_Put_Deke", GetPutDekeTimeoutMs, ct);
    }
}
