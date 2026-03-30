using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.Models;
using IndustrialAutomation.Infrastructure.Controllers;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

/// <summary>
/// 24BJ8 鎖螺絲站服務實作
/// 使用 SimplePlcController 操作 EM 地址
/// IO 名稱對應參考 IoControlPageViewModel
/// </summary>
public class ScrewingStationService : IScrewingStationService
{
    private readonly SimplePlcController _plc;
    private readonly ILogger<ScrewingStationService> _logger;

    private const int CylinderTimeout = 3000;

    // ===== 輸入定義 (EM 地址, bit 位置) =====
    // EM5000 鎖螺絲區
    private static readonly (string Em, int Bit) IN_PCBA有料 = ("EM5000", 4);
    private static readonly (string Em, int Bit) IN_緩衝進料滿料 = ("EM5000", 5);
    private static readonly (string Em, int Bit) IN_緩衝進料到位 = ("EM5000", 6);
    private static readonly (string Em, int Bit) IN_緩衝擋料氣缸上 = ("EM5000", 7);
    private static readonly (string Em, int Bit) IN_緩衝擋料氣缸下 = ("EM5000", 8);
    private static readonly (string Em, int Bit) IN_進料感測 = ("EM5000", 9);
    private static readonly (string Em, int Bit) IN_頂升氣缸上 = ("EM5000", 10);
    private static readonly (string Em, int Bit) IN_頂升氣缸下 = ("EM5000", 11);
    private static readonly (string Em, int Bit) IN_出料擋料氣缸上 = ("EM5000", 12);
    private static readonly (string Em, int Bit) IN_出料擋料氣缸下 = ("EM5000", 13);
    private static readonly (string Em, int Bit) IN_出料感測 = ("EM5000", 14);
    private static readonly (string Em, int Bit) IN_蓋板有料 = ("EM5000", 15);

    // EM5001 NG 感測
    private static readonly (string Em, int Bit) IN_NG感測1 = ("EM5001", 12);
    private static readonly (string Em, int Bit) IN_NG感測2 = ("EM5001", 13);
    private static readonly (string Em, int Bit) IN_NG感測3 = ("EM5001", 14);
    private static readonly (string Em, int Bit) IN_NG感測4 = ("EM5001", 15);

    // EM5004 鎖螺絲通訊
    private static readonly (string Em, int Bit) IN_螺絲機A就緒 = ("EM5004", 3);
    private static readonly (string Em, int Bit) IN_螺絲機A完成 = ("EM5004", 4);
    private static readonly (string Em, int Bit) IN_螺絲機B就緒 = ("EM5004", 5);
    private static readonly (string Em, int Bit) IN_螺絲機B完成 = ("EM5004", 6);
    private static readonly (string Em, int Bit) IN_螺絲機警報 = ("EM5004", 7);

    // EM5005 鎖螺絲治具
    private static readonly (string Em, int Bit) IN_治具1有料 = ("EM5005", 0);
    private static readonly (string Em, int Bit) IN_治具1側推原點 = ("EM5005", 1);
    private static readonly (string Em, int Bit) IN_治具1側推到位 = ("EM5005", 2);
    private static readonly (string Em, int Bit) IN_治具1下壓上 = ("EM5005", 3);
    private static readonly (string Em, int Bit) IN_治具1下壓下 = ("EM5005", 4);
    private static readonly (string Em, int Bit) IN_治具2有料 = ("EM5005", 5);
    private static readonly (string Em, int Bit) IN_治具2側推原點 = ("EM5005", 6);
    private static readonly (string Em, int Bit) IN_治具2側推到位 = ("EM5005", 7);
    private static readonly (string Em, int Bit) IN_治具2下壓上 = ("EM5005", 8);
    private static readonly (string Em, int Bit) IN_治具2下壓下 = ("EM5005", 9);

    // ===== 輸出定義 (EM 地址, bit 位置) =====
    // EM5100 鎖螺絲區
    private static readonly (string Em, int Bit) OUT_緩衝擋料氣缸上 = ("EM5100", 6);
    private static readonly (string Em, int Bit) OUT_緩衝擋料氣缸下 = ("EM5100", 7);
    private static readonly (string Em, int Bit) OUT_頂升氣缸上 = ("EM5100", 8);
    private static readonly (string Em, int Bit) OUT_頂升氣缸下 = ("EM5100", 9);
    private static readonly (string Em, int Bit) OUT_出料擋料氣缸上 = ("EM5100", 10);
    private static readonly (string Em, int Bit) OUT_出料擋料氣缸下 = ("EM5100", 11);

    // EM5102 鎖螺絲治具
    private static readonly (string Em, int Bit) OUT_治具1側推原點 = ("EM5102", 8);
    private static readonly (string Em, int Bit) OUT_治具1側推到位 = ("EM5102", 9);
    private static readonly (string Em, int Bit) OUT_治具1下壓上 = ("EM5102", 10);
    private static readonly (string Em, int Bit) OUT_治具1下壓下 = ("EM5102", 11);
    private static readonly (string Em, int Bit) OUT_治具2側推原點 = ("EM5102", 12);
    private static readonly (string Em, int Bit) OUT_治具2側推到位 = ("EM5102", 13);
    private static readonly (string Em, int Bit) OUT_治具2下壓上 = ("EM5102", 14);
    private static readonly (string Em, int Bit) OUT_治具2下壓下 = ("EM5102", 15);

    // EM5103 鎖螺絲控制
    private static readonly (string Em, int Bit) OUT_螺絲機A運行 = ("EM5103", 12);
    private static readonly (string Em, int Bit) OUT_螺絲機B運行 = ("EM5103", 13);
    private static readonly (string Em, int Bit) OUT_螺絲機停止 = ("EM5103", 14);
    private static readonly (string Em, int Bit) OUT_螺絲機復歸 = ("EM5103", 15);

    public ScrewingStationService(SimplePlcController plc, ILogger<ScrewingStationService> logger)
    {
        _plc = plc;
        _logger = logger;
    }

    // ========================================
    // 阻擋氣缸控制
    // ========================================

    public async Task<CylinderResult> BufferBlockUpAsync(CancellationToken ct)
    {
        _logger.LogDebug("[Buffer擋料] 上升...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_緩衝擋料氣缸上,
            outputOff: OUT_緩衝擋料氣缸下,
            leaveInput: IN_緩衝擋料氣缸下,
            arriveInput: IN_緩衝擋料氣缸上,
            errorCode: ErrorCode.E1101,
            ct);
    }

    public async Task<CylinderResult> BufferBlockDownAsync(CancellationToken ct)
    {
        _logger.LogDebug("[Buffer擋料] 下降...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_緩衝擋料氣缸下,
            outputOff: OUT_緩衝擋料氣缸上,
            leaveInput: IN_緩衝擋料氣缸上,
            arriveInput: IN_緩衝擋料氣缸下,
            errorCode: ErrorCode.E1103,
            ct);
    }

    public async Task<CylinderResult> OutfeedBlockUpAsync(CancellationToken ct)
    {
        _logger.LogDebug("[出料擋料] 上升...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_出料擋料氣缸上,
            outputOff: OUT_出料擋料氣缸下,
            leaveInput: IN_出料擋料氣缸下,
            arriveInput: IN_出料擋料氣缸上,
            errorCode: ErrorCode.E1102,
            ct);
    }

    public async Task<CylinderResult> OutfeedBlockDownAsync(CancellationToken ct)
    {
        _logger.LogDebug("[出料擋料] 下降...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_出料擋料氣缸下,
            outputOff: OUT_出料擋料氣缸上,
            leaveInput: IN_出料擋料氣缸上,
            arriveInput: IN_出料擋料氣缸下,
            errorCode: ErrorCode.E1113,
            ct);
    }

    // ========================================
    // 頂升氣缸控制
    // ========================================

    public async Task<CylinderResult> LiftUpAsync(CancellationToken ct)
    {
        _logger.LogDebug("[頂升] 上升...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_頂升氣缸上,
            outputOff: OUT_頂升氣缸下,
            leaveInput: IN_頂升氣缸下,
            arriveInput: IN_頂升氣缸上,
            errorCode: ErrorCode.E1106,
            ct);
    }

    public async Task<CylinderResult> LiftDownAsync(CancellationToken ct)
    {
        _logger.LogDebug("[頂升] 下降...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_頂升氣缸下,
            outputOff: OUT_頂升氣缸上,
            leaveInput: IN_頂升氣缸上,
            arriveInput: IN_頂升氣缸下,
            errorCode: ErrorCode.E1112,
            ct);
    }

    // ========================================
    // 載盤1 治具控制（A 區）
    // ========================================

    public async Task<CylinderResult> Plate1SidePushToPositionAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤1側推] 到位...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具1側推到位,
            outputOff: OUT_治具1側推原點,
            leaveInput: IN_治具1側推原點,
            arriveInput: IN_治具1側推到位,
            errorCode: ErrorCode.E1108,
            ct);
    }

    public async Task<CylinderResult> Plate1SidePushToOriginAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤1側推] 回原位...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具1側推原點,
            outputOff: OUT_治具1側推到位,
            leaveInput: IN_治具1側推到位,
            arriveInput: IN_治具1側推原點,
            errorCode: ErrorCode.E1111,
            ct);
    }

    public async Task<CylinderResult> Plate1PressDownAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤1下壓] 下降...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具1下壓下,
            outputOff: OUT_治具1下壓上,
            leaveInput: IN_治具1下壓上,
            arriveInput: IN_治具1下壓下,
            errorCode: ErrorCode.E1109,
            ct);
    }

    public async Task<CylinderResult> Plate1PressUpAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤1下壓] 上升...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具1下壓上,
            outputOff: OUT_治具1下壓下,
            leaveInput: IN_治具1下壓下,
            arriveInput: IN_治具1下壓上,
            errorCode: ErrorCode.E1110,
            ct);
    }

    // ========================================
    // 載盤2 治具控制（B 區）
    // ========================================

    public async Task<CylinderResult> Plate2SidePushToPositionAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤2側推] 到位...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具2側推到位,
            outputOff: OUT_治具2側推原點,
            leaveInput: IN_治具2側推原點,
            arriveInput: IN_治具2側推到位,
            errorCode: ErrorCode.E1120,
            ct);
    }

    public async Task<CylinderResult> Plate2SidePushToOriginAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤2側推] 回原位...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具2側推原點,
            outputOff: OUT_治具2側推到位,
            leaveInput: IN_治具2側推到位,
            arriveInput: IN_治具2側推原點,
            errorCode: ErrorCode.E1119,
            ct);
    }

    public async Task<CylinderResult> Plate2PressDownAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤2下壓] 下降...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具2下壓下,
            outputOff: OUT_治具2下壓上,
            leaveInput: IN_治具2下壓上,
            arriveInput: IN_治具2下壓下,
            errorCode: ErrorCode.E1121,
            ct);
    }

    public async Task<CylinderResult> Plate2PressUpAsync(CancellationToken ct)
    {
        _logger.LogDebug("[載盤2下壓] 上升...");
        return await ExecuteCylinderAsync(
            outputOn: OUT_治具2下壓上,
            outputOff: OUT_治具2下壓下,
            leaveInput: IN_治具2下壓下,
            arriveInput: IN_治具2下壓上,
            errorCode: ErrorCode.E1118,
            ct);
    }

    // ========================================
    // 螺絲機控制
    // ========================================

    public async Task NotifyScrewingAreaAStartAsync(CancellationToken ct)
    {
        _logger.LogDebug("[螺絲機A] 啟動信號 ON");
        await WriteOutputAsync(OUT_螺絲機A運行, true);
    }

    public async Task NotifyScrewingAreaAStopAsync(CancellationToken ct)
    {
        _logger.LogDebug("[螺絲機A] 啟動信號 OFF");
        await WriteOutputAsync(OUT_螺絲機A運行, false);
    }

    public async Task NotifyScrewingAreaBStartAsync(CancellationToken ct)
    {
        _logger.LogDebug("[螺絲機B] 啟動信號 ON");
        await WriteOutputAsync(OUT_螺絲機B運行, true);
    }

    public async Task NotifyScrewingAreaBStopAsync(CancellationToken ct)
    {
        _logger.LogDebug("[螺絲機B] 啟動信號 OFF");
        await WriteOutputAsync(OUT_螺絲機B運行, false);
    }

    public async Task SendScrewingResetAsync(CancellationToken ct)
    {
        _logger.LogDebug("[螺絲機] 復位信號");
        await WriteOutputAsync(OUT_螺絲機復歸, true);
        await Task.Delay(100, ct);
        await WriteOutputAsync(OUT_螺絲機復歸, false);
    }

    // ========================================
    // 信號等待
    // ========================================

    public async Task<bool> WaitBufferMaterialAsync(int timeoutMs, CancellationToken ct)
    {
        _logger.LogDebug("[等待] Buffer區有料...");
        return await WaitForSignalAsync(IN_緩衝進料滿料, true, timeoutMs, ct);
    }

    public async Task<bool> WaitInfeedArrivalAsync(int timeoutMs, CancellationToken ct)
    {
        _logger.LogDebug("[等待] 載板進料到位...");
        return await WaitForSignalAsync(IN_進料感測, true, timeoutMs, ct);
    }

    public async Task<bool> WaitOutfeedCompleteAsync(int timeoutMs, CancellationToken ct)
    {
        _logger.LogDebug("[等待] 出料完成...");
        return await WaitForSignalAsync(IN_出料感測, true, timeoutMs, ct);
    }

    public async Task<bool> WaitScrewingAreaAReadyAsync(int timeoutMs, CancellationToken ct)
    {
        _logger.LogDebug("[等待] 螺絲機A區Ready...");
        return await WaitForSignalAsync(IN_螺絲機A就緒, true, timeoutMs, ct);
    }

    public async Task<bool> WaitScrewingAreaACompleteAsync(int timeoutMs, CancellationToken ct)
    {
        _logger.LogDebug("[等待] 螺絲機A區完成...");
        return await WaitForSignalAsync(IN_螺絲機A完成, true, timeoutMs, ct);
    }

    public async Task<bool> WaitScrewingAreaBReadyAsync(int timeoutMs, CancellationToken ct)
    {
        _logger.LogDebug("[等待] 螺絲機B區Ready...");
        return await WaitForSignalAsync(IN_螺絲機B就緒, true, timeoutMs, ct);
    }

    public async Task<bool> WaitScrewingAreaBCompleteAsync(int timeoutMs, CancellationToken ct)
    {
        _logger.LogDebug("[等待] 螺絲機B區完成...");
        return await WaitForSignalAsync(IN_螺絲機B完成, true, timeoutMs, ct);
    }

    // ========================================
    // 有料檢知
    // ========================================

    public async Task<bool> CheckPcbaMaterialAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_PCBA有料);
    }

    public async Task<bool> CheckCoverMaterialAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_蓋板有料);
    }

    public async Task<bool> CheckPlate1MaterialAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_治具1有料);
    }

    public async Task<bool> CheckPlate2MaterialAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_治具2有料);
    }

    // ========================================
    // 狀態檢查
    // ========================================

    public async Task<bool> CheckScrewingAlarmAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_螺絲機警報);
    }

    public async Task<bool> CheckScrewingNgAsync(CancellationToken ct)
    {
        var ng1 = await ReadInputAsync(IN_NG感測1);
        var ng2 = await ReadInputAsync(IN_NG感測2);
        var ng3 = await ReadInputAsync(IN_NG感測3);
        var ng4 = await ReadInputAsync(IN_NG感測4);
        return ng1 || ng2 || ng3 || ng4;
    }

    public Task<bool> CheckSafetyDoorAsync(CancellationToken ct)
    {
        // TODO: 確認安全門 IO 點位
        return Task.FromResult(false);
    }

    public Task<bool> CheckEmergencyStopAsync(CancellationToken ct)
    {
        // TODO: 確認緊急停止 IO 點位
        return Task.FromResult(false);
    }

    // ========================================
    // 區域狀態讀取（狀態驅動用）
    // ========================================

    public async Task<AreaState> ReadInfeedStateAsync(CancellationToken ct)
    {
        // 進料區有料條件：緩衝進料滿料 + PCBA有料 + 蓋板有料
        var bufferFull = await ReadInputAsync(IN_緩衝進料滿料);
        var hasPcba = await ReadInputAsync(IN_PCBA有料);
        var hasCover = await ReadInputAsync(IN_蓋板有料);

        if (bufferFull && hasPcba && hasCover)
            return AreaState.HasMaterial;

        return AreaState.Empty;
    }

    public async Task<AreaState> ReadAreaAStateAsync(CancellationToken ct)
    {
        var hasMaterial = await ReadInputAsync(IN_治具1有料);
        var completed = await ReadInputAsync(IN_螺絲機A完成);
        var ready = await ReadInputAsync(IN_螺絲機A就緒);

        if (!hasMaterial)
            return AreaState.Empty;

        if (completed)
            return AreaState.Completed;

        // 有料但未完成 → 加工中或待加工
        if (!ready)
            return AreaState.Processing;

        return AreaState.HasMaterial;
    }

    public async Task<AreaState> ReadAreaBStateAsync(CancellationToken ct)
    {
        var hasMaterial = await ReadInputAsync(IN_治具2有料);
        var completed = await ReadInputAsync(IN_螺絲機B完成);
        var ready = await ReadInputAsync(IN_螺絲機B就緒);

        if (!hasMaterial)
            return AreaState.Empty;

        if (completed)
            return AreaState.Completed;

        // 有料但未完成 → 加工中或待加工
        if (!ready)
            return AreaState.Processing;

        return AreaState.HasMaterial;
    }

    public async Task<AreaState> ReadOutfeedStateAsync(CancellationToken ct)
    {
        var hasProduct = await ReadInputAsync(IN_出料感測);
        return hasProduct ? AreaState.HasMaterial : AreaState.Empty;
    }

    // ========================================
    // 完成信號讀取（上升沿檢測用）
    // ========================================

    public async Task<bool> ReadAreaACompleteSignalAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_螺絲機A完成);
    }

    public async Task<bool> ReadAreaBCompleteSignalAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_螺絲機B完成);
    }

    public async Task<bool> ReadAreaAReadySignalAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_螺絲機A就緒);
    }

    public async Task<bool> ReadAreaBReadySignalAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_螺絲機B就緒);
    }

    // ========================================
    // 私有輔助方法（照抄 IoControlPageViewModel）
    // ========================================

    /// <summary>
    /// 讀取輸入（照抄 IoControlPageViewModel.GetInputAsync）
    /// </summary>
    private async Task<bool> ReadInputAsync((string Em, int Bit) input)
    {
        try
        {
            var readResult = await _plc.ReadEmWordHexStringAsync(input.Em);
            if (!readResult.Success) return false;

            if (int.TryParse(readResult.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                int hexNumber = Convert.ToInt32(actualHexValue, 16);
                int bitValue = 1 << input.Bit;
                return (hexNumber & bitValue) != 0;
            }
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[PLC] 讀取 {Em} bit{Bit} 失敗", input.Em, input.Bit);
            return false;
        }
    }

    /// <summary>
    /// 寫入輸出（照抄 IoControlPageViewModel 累積值寫入邏輯）
    /// </summary>
    private async Task WriteOutputAsync((string Em, int Bit) output, bool value)
    {
        try
        {
            // 先讀取當前值
            var readResult = await _plc.ReadEmWordHexStringAsync(output.Em);
            int currentValue = 0;
            if (readResult.Success && int.TryParse(readResult.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                currentValue = Convert.ToInt32(actualHexValue, 16);
            }

            // 設定或清除位元
            int bitMask = 1 << output.Bit;
            int newValue = value ? (currentValue | bitMask) : (currentValue & ~bitMask);

            // 寫入
            var success = await _plc.WriteEmWordAsync(output.Em, (ushort)newValue);
            if (!success)
            {
                _logger.LogWarning("[PLC] 寫入 {Em} bit{Bit} = {Value} 失敗", output.Em, output.Bit, value);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "[PLC] 寫入 {Em} bit{Bit} = {Value} 異常", output.Em, output.Bit, value);
        }
    }

    /// <summary>
    /// 執行氣缸動作（含雙重確認）
    /// </summary>
    private async Task<CylinderResult> ExecuteCylinderAsync(
        (string Em, int Bit) outputOn,
        (string Em, int Bit) outputOff,
        (string Em, int Bit) leaveInput,
        (string Em, int Bit) arriveInput,
        ErrorCode errorCode,
        CancellationToken ct)
    {
        // 1. 關閉對向電磁閥
        await WriteOutputAsync(outputOff, false);

        // 2. 輸出 ON
        await WriteOutputAsync(outputOn, true);

        // 3. 等待離開原位 + 到達目標
        var deadline = DateTime.Now.AddMilliseconds(CylinderTimeout);
        while (DateTime.Now < deadline)
        {
            ct.ThrowIfCancellationRequested();

            var left = await ReadInputAsync(leaveInput);     // 應為 OFF
            var arrived = await ReadInputAsync(arriveInput); // 應為 ON

            if (!left && arrived)
            {
                _logger.LogDebug("[氣缸] {Em} bit{Bit} 動作完成", outputOn.Em, outputOn.Bit);
                return new CylinderResult(true);
            }

            await Task.Delay(50, ct);
        }

        // 4. 逾時
        _logger.LogWarning("[氣缸] {Em} bit{Bit} 動作逾時，錯誤代碼: {Error}", outputOn.Em, outputOn.Bit, errorCode);
        return new CylinderResult(false, errorCode);
    }

    /// <summary>
    /// 等待輸入信號
    /// </summary>
    private async Task<bool> WaitForSignalAsync(
        (string Em, int Bit) input,
        bool expectedValue,
        int timeoutMs,
        CancellationToken ct)
    {
        if (timeoutMs == Timeout.Infinite)
        {
            while (true)
            {
                ct.ThrowIfCancellationRequested();
                if (await ReadInputAsync(input) == expectedValue)
                    return true;
                await Task.Delay(100, ct);
            }
        }

        var deadline = DateTime.Now.AddMilliseconds(timeoutMs);
        while (DateTime.Now < deadline)
        {
            ct.ThrowIfCancellationRequested();
            if (await ReadInputAsync(input) == expectedValue)
                return true;
            await Task.Delay(50, ct);
        }

        _logger.LogWarning("[等待] {Em} bit{Bit} 未達預期值 {Expected}，逾時", input.Em, input.Bit, expectedValue);
        return false;
    }
}
