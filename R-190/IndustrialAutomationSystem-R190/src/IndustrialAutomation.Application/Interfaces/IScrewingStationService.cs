using IndustrialAutomation.Application.Models;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// 24BJ8 鎖螺絲站服務介面
/// 封裝 PLC IO 控制（氣缸、治具、螺絲機通訊）
/// </summary>
public interface IScrewingStationService
{
    // ===== 阻擋氣缸控制 =====

    /// <summary>Buffer 擋料氣缸上升</summary>
    Task<CylinderResult> BufferBlockUpAsync(CancellationToken ct);

    /// <summary>Buffer 擋料氣缸下降</summary>
    Task<CylinderResult> BufferBlockDownAsync(CancellationToken ct);

    /// <summary>出料擋料氣缸上升</summary>
    Task<CylinderResult> OutfeedBlockUpAsync(CancellationToken ct);

    /// <summary>出料擋料氣缸下降</summary>
    Task<CylinderResult> OutfeedBlockDownAsync(CancellationToken ct);

    // ===== 頂升氣缸控制 =====

    /// <summary>頂升氣缸上升</summary>
    Task<CylinderResult> LiftUpAsync(CancellationToken ct);

    /// <summary>頂升氣缸下降</summary>
    Task<CylinderResult> LiftDownAsync(CancellationToken ct);

    // ===== 載盤1 治具控制（A 區）=====

    /// <summary>載盤1 側推到位</summary>
    Task<CylinderResult> Plate1SidePushToPositionAsync(CancellationToken ct);

    /// <summary>載盤1 側推回原位</summary>
    Task<CylinderResult> Plate1SidePushToOriginAsync(CancellationToken ct);

    /// <summary>載盤1 下壓下降</summary>
    Task<CylinderResult> Plate1PressDownAsync(CancellationToken ct);

    /// <summary>載盤1 下壓上升</summary>
    Task<CylinderResult> Plate1PressUpAsync(CancellationToken ct);

    // ===== 載盤2 治具控制（B 區）=====

    /// <summary>載盤2 側推到位</summary>
    Task<CylinderResult> Plate2SidePushToPositionAsync(CancellationToken ct);

    /// <summary>載盤2 側推回原位</summary>
    Task<CylinderResult> Plate2SidePushToOriginAsync(CancellationToken ct);

    /// <summary>載盤2 下壓下降</summary>
    Task<CylinderResult> Plate2PressDownAsync(CancellationToken ct);

    /// <summary>載盤2 下壓上升</summary>
    Task<CylinderResult> Plate2PressUpAsync(CancellationToken ct);

    // ===== 螺絲機控制 =====

    /// <summary>通知螺絲機 A 區啟動</summary>
    Task NotifyScrewingAreaAStartAsync(CancellationToken ct);

    /// <summary>通知螺絲機 A 區停止</summary>
    Task NotifyScrewingAreaAStopAsync(CancellationToken ct);

    /// <summary>通知螺絲機 B 區啟動</summary>
    Task NotifyScrewingAreaBStartAsync(CancellationToken ct);

    /// <summary>通知螺絲機 B 區停止</summary>
    Task NotifyScrewingAreaBStopAsync(CancellationToken ct);

    /// <summary>發送螺絲機復位信號</summary>
    Task SendScrewingResetAsync(CancellationToken ct);

    // ===== 信號等待 =====

    /// <summary>等待 Buffer 區有料</summary>
    Task<bool> WaitBufferMaterialAsync(int timeoutMs, CancellationToken ct);

    /// <summary>等待載板進料到位</summary>
    Task<bool> WaitInfeedArrivalAsync(int timeoutMs, CancellationToken ct);

    /// <summary>等待出料完成</summary>
    Task<bool> WaitOutfeedCompleteAsync(int timeoutMs, CancellationToken ct);

    /// <summary>等待螺絲機 A 區 Ready</summary>
    Task<bool> WaitScrewingAreaAReadyAsync(int timeoutMs, CancellationToken ct);

    /// <summary>等待螺絲機 A 區完成</summary>
    Task<bool> WaitScrewingAreaACompleteAsync(int timeoutMs, CancellationToken ct);

    /// <summary>等待螺絲機 B 區 Ready</summary>
    Task<bool> WaitScrewingAreaBReadyAsync(int timeoutMs, CancellationToken ct);

    /// <summary>等待螺絲機 B 區完成</summary>
    Task<bool> WaitScrewingAreaBCompleteAsync(int timeoutMs, CancellationToken ct);

    // ===== 有料檢知 =====

    /// <summary>檢查 PCBA 有料</summary>
    Task<bool> CheckPcbaMaterialAsync(CancellationToken ct);

    /// <summary>檢查底蓋有料</summary>
    Task<bool> CheckCoverMaterialAsync(CancellationToken ct);

    /// <summary>檢查載盤1 有料</summary>
    Task<bool> CheckPlate1MaterialAsync(CancellationToken ct);

    /// <summary>檢查載盤2 有料</summary>
    Task<bool> CheckPlate2MaterialAsync(CancellationToken ct);

    // ===== 狀態檢查 =====

    /// <summary>檢查螺絲機報警</summary>
    Task<bool> CheckScrewingAlarmAsync(CancellationToken ct);

    /// <summary>檢查鎖螺絲 NG（R112~R115 任一 ON）</summary>
    Task<bool> CheckScrewingNgAsync(CancellationToken ct);

    /// <summary>檢查安全門</summary>
    Task<bool> CheckSafetyDoorAsync(CancellationToken ct);

    /// <summary>檢查緊急停止</summary>
    Task<bool> CheckEmergencyStopAsync(CancellationToken ct);

    // ===== 區域狀態讀取（狀態驅動用）=====

    /// <summary>
    /// 讀取進料區狀態
    /// 判斷條件：緩衝進料滿料 + PCBA有料 + 蓋板有料
    /// </summary>
    Task<AreaState> ReadInfeedStateAsync(CancellationToken ct);

    /// <summary>
    /// 讀取 A 區狀態
    /// 判斷條件：治具1有料 + 螺絲機A完成信號
    /// </summary>
    Task<AreaState> ReadAreaAStateAsync(CancellationToken ct);

    /// <summary>
    /// 讀取 B 區狀態
    /// 判斷條件：治具2有料 + 螺絲機B完成信號
    /// </summary>
    Task<AreaState> ReadAreaBStateAsync(CancellationToken ct);

    /// <summary>
    /// 讀取出料區狀態
    /// 判斷條件：出料感測
    /// </summary>
    Task<AreaState> ReadOutfeedStateAsync(CancellationToken ct);

    // ===== 完成信號讀取（上升沿檢測用）=====

    /// <summary>讀取 A 區完成信號（原始值）</summary>
    Task<bool> ReadAreaACompleteSignalAsync(CancellationToken ct);

    /// <summary>讀取 B 區完成信號（原始值）</summary>
    Task<bool> ReadAreaBCompleteSignalAsync(CancellationToken ct);

    /// <summary>讀取 A 區 Ready 信號（原始值）</summary>
    Task<bool> ReadAreaAReadySignalAsync(CancellationToken ct);

    /// <summary>讀取 B 區 Ready 信號（原始值）</summary>
    Task<bool> ReadAreaBReadySignalAsync(CancellationToken ct);
}

/// <summary>
/// 區域狀態（狀態驅動用）
/// </summary>
public enum AreaState
{
    /// <summary>空：無料</summary>
    Empty,

    /// <summary>有料：新料待加工</summary>
    HasMaterial,

    /// <summary>加工中：螺絲機正在運行</summary>
    Processing,

    /// <summary>完成：加工完成待取走</summary>
    Completed
}

/// <summary>
/// 氣缸動作結果
/// </summary>
public record CylinderResult(bool Success, ErrorCode? ErrorCode = null);
