using IndustrialAutomation.Application.Models;

namespace IndustrialAutomation.Application.Interfaces;

/// <summary>
/// R-190 氣嘴組裝站 PLC IO 服務介面
///
/// 負責：
/// - 主軌道進出料（Buffer→載板→頂升→檢查→出料）
/// - 供料機 IO 控制（送料/推出/收回）
/// - 取料旋轉 18 步（工位一）
/// - 螺絲鎖附 13 步（工位二）
/// - PLC 握手取料 6 步（工位三，EM5230/EM5240）
/// - 雷射測距感測器（DM10401/10406/10411）
/// - 工位一解鎖氣缸（OUT65/OUT66）
/// </summary>
public interface IBatteryStationService
{
    // ===== 安全檢查 =====

    Task<bool> IsEmergencyStopAsync(CancellationToken ct = default);
    Task<bool> IsSafetyDoorOpenAsync(CancellationToken ct = default);
    Task<bool> IsPlcConnectedAsync(CancellationToken ct = default);

    // ========================================
    // 主軌道進出料（EM5000 bits 5-15 / EM5100 bits 6-11）
    // ========================================

    Task<CylinderResult> BufferBlockUpAsync(CancellationToken ct = default);
    Task<CylinderResult> BufferBlockDownAsync(CancellationToken ct = default);
    Task<CylinderResult> OutfeedBlockUpAsync(CancellationToken ct = default);
    Task<CylinderResult> OutfeedBlockDownAsync(CancellationToken ct = default);
    Task<CylinderResult> LiftUpAsync(CancellationToken ct = default);
    Task<CylinderResult> LiftDownAsync(CancellationToken ct = default);

    Task<bool> WaitBufferMaterialAsync(int timeoutMs, CancellationToken ct = default);
    Task<bool> WaitInfeedArrivalAsync(int timeoutMs, CancellationToken ct = default);
    Task<bool> WaitOutfeedCompleteAsync(int timeoutMs, CancellationToken ct = default);

    /// <summary>
    /// 檢查底蓋有料（IN16 = EM5000.bit15）
    /// ON = 有料，OFF = 空載盤
    /// </summary>
    Task<bool> HasBottomCoverAsync(CancellationToken ct = default);

    // ========================================
    // 供料機 IO（獨立線，EM5001/EM5003 輸入，EM5101/EM5103 輸出）
    // ========================================

    /// <summary>檢查供料機是否到位（IN25+IN26 都 ON = 滿料停止）</summary>
    Task<bool> IsFeederFullAsync(CancellationToken ct = default);

    /// <summary>檢查輸送帶有料（IN24 ON = 有料，OFF = 無料需頂料）</summary>
    Task<bool> IsFeederConveyorHasMaterialAsync(CancellationToken ct = default);

    /// <summary>檢查 IN26 到位檢知</summary>
    Task<bool> IsFeederArrivedAsync(CancellationToken ct = default);

    /// <summary>送料啟動（OUT27 輸送帶 + OUT28 振動盤 ON）</summary>
    Task FeedStartAsync(CancellationToken ct = default);

    /// <summary>送料停止（OUT27 + OUT28 OFF）</summary>
    Task FeedStopAsync(CancellationToken ct = default);

    /// <summary>上頂氣缸上（OUT25 ON）→ 等待 IN27 ON</summary>
    Task<CylinderResult> FeederLiftUpAsync(CancellationToken ct = default);

    /// <summary>上頂氣缸下（OUT26 ON）→ 等待 IN28 ON</summary>
    Task<CylinderResult> FeederLiftDownAsync(CancellationToken ct = default);

    /// <summary>
    /// 供料機推出（OUT57 ON/OUT58 OFF + OUT23 ON/OUT24 OFF）
    /// → 等待 IN61+IN29 ON
    /// </summary>
    Task<CylinderResult> FeederPushOutAsync(CancellationToken ct = default);

    /// <summary>
    /// 供料機收回（OUT57 OFF/OUT58 ON + OUT23 OFF/OUT24 ON）
    /// </summary>
    Task<CylinderResult> FeederRetractAsync(CancellationToken ct = default);

    /// <summary>確認供料機已推出到位（IN61+IN29 = ON）</summary>
    Task<bool> IsFeederPushedOutAsync(CancellationToken ct = default);

    // ========================================
    // 下層出料阻擋 + 回流電梯（EM5003/EM5103）
    // ========================================

    /// <summary>下層出料阻擋氣缸上升（OUT49 ON / OUT50 OFF → IN50 ON）</summary>
    Task<CylinderResult> LowerBlockUpAsync(CancellationToken ct = default);

    /// <summary>下層出料阻擋氣缸下降（OUT50 ON / OUT49 OFF → IN51 ON）</summary>
    Task<CylinderResult> LowerBlockDownAsync(CancellationToken ct = default);

    /// <summary>電梯上升（OUT55 ON / OUT56 OFF → IN57 ON）</summary>
    Task<CylinderResult> ElevatorUpAsync(CancellationToken ct = default);

    /// <summary>電梯下降（OUT56 ON / OUT55 OFF → IN58 ON）</summary>
    Task<CylinderResult> ElevatorDownAsync(CancellationToken ct = default);

    /// <summary>確認電梯在上位（IN57 ON）</summary>
    Task<bool> IsElevatorAtTopAsync(CancellationToken ct = default);

    /// <summary>等待電梯上位有料（IN60 ON）</summary>
    Task<bool> WaitElevatorTopMaterialAsync(int timeoutMs, CancellationToken ct = default);

    /// <summary>等待電梯下位有料（IN59 ON）</summary>
    Task<bool> WaitElevatorBottomMaterialAsync(int timeoutMs, CancellationToken ct = default);

    // ========================================
    // 工位一：解鎖氣缸（OUT65/OUT66 → IN65/IN66）
    // ========================================

    /// <summary>工位一解鎖氣缸開（OUT65 ON / OUT66 OFF → IN65 ON）</summary>
    Task<CylinderResult> Station1UnlockOpenAsync(CancellationToken ct = default);

    /// <summary>工位一解鎖氣缸閉（OUT66 ON / OUT65 OFF → IN66 ON）</summary>
    Task<CylinderResult> Station1UnlockCloseAsync(CancellationToken ct = default);

    // ========================================
    // 工位一：取料旋轉 18 步
    // （EM5004.bit6-15 / EM5005.bit0-2 輸入，EM5104.bit6-15 / EM5105.bit0-1 輸出）
    // ========================================

    /// <summary>取料旋轉 Step 1~14：把料移到手臂可取位置</summary>
    Task<StepResult> ExecutePickRotatePhase1Async(CancellationToken ct = default);

    /// <summary>取料旋轉 Step 15~18：手臂取走後復位</summary>
    Task<StepResult> ExecutePickRotatePhase2Async(CancellationToken ct = default);

    // ========================================
    // 工位二：螺絲鎖附 13 步
    // （EM5002 / EM5004.bit2-3 輸入，EM5102 / EM5104.bit2-3 輸出）
    // ========================================

    /// <summary>執行螺絲鎖附完整 13 步（含 Step 5 重試 3 次）</summary>
    Task<StepResult> ExecuteScrewFasteningAsync(CancellationToken ct = default);

    // ========================================
    // 工位三：PLC 握手取料 6 步（EM5230/EM5240 + OUT69/OUT70）
    // ========================================

    /// <summary>執行 PLC 握手取料完整 6 步</summary>
    Task<StepResult> ExecutePlcHandshakeAsync(CancellationToken ct = default);

    // ========================================
    // 雷射測距感測器（DM 暫存器）
    // ========================================

    /// <summary>
    /// 讀取工位雷射測距值
    /// 工位一: DM10401, 工位二: DM10406, 工位三: DM10411
    /// 有料條件: 值 &lt; 5000
    /// </summary>
    Task<int?> ReadLaserSensorAsync(int stationNumber, CancellationToken ct = default);

    /// <summary>
    /// 檢查指定工位是否有料（雷射值 &lt; 5000）
    /// </summary>
    Task<bool> HasMaterialAtStationAsync(int stationNumber, CancellationToken ct = default);
}

// ===== 結果型別 =====

/// <summary>
/// 多步驟流程結果
/// </summary>
public record StepResult
{
    /// <summary>是否成功</summary>
    public bool Success { get; init; }

    /// <summary>錯誤代碼（失敗時）</summary>
    public ErrorCode? ErrorCode { get; init; }

    /// <summary>失敗的步驟編號（從1開始）</summary>
    public int? FailedStep { get; init; }

    public static StepResult Ok() => new() { Success = true };

    public static StepResult Fail(ErrorCode code, int step) => new()
    {
        Success = false,
        ErrorCode = code,
        FailedStep = step
    };
}
