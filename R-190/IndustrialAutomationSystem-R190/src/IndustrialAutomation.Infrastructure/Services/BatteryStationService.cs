using System.Threading;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.Models;
using IndustrialAutomation.Infrastructure.Controllers;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

/// <summary>
/// R-190 氣嘴組裝站 PLC IO 服務實作
/// 透過 IPlcIoService 操作 PLC IO，確保與 IO 頁面使用相同的觸發方法
///
/// IO 映射範圍：
/// - 主軌道：EM5000 bits 5-15 (IN) / EM5100 bits 6-11 (OUT)
/// - 供料機：EM5001 bits 8-13, EM5003 bits 12-13 (IN) / EM5101 bits 6-11, EM5103 bits 8-9 (OUT)
/// - 取料旋轉：EM5004 bits 6-15, EM5005 bits 0-2 (IN) / EM5104 bits 6-15, EM5105 bits 0-1 (OUT)
/// - 螺絲鎖附：EM5002 bits 0,7-10, EM5004 bits 2-3 (IN) / EM5102 bits 0,4,6-9, EM5104 bits 2-3 (OUT)
/// - PLC握手：EM5230 bits 0-1 (IN) / EM5240 bit 0 (OUT), EM5004 bits 4-5 / EM5104 bits 4-5 (氣缸)
/// - 工位一解鎖：EM5004 bits 0-1 (IN) / EM5104 bits 0-1 (OUT)
/// </summary>
public class BatteryStationService : IBatteryStationService
{
    private readonly SimplePlcController _plc;
    private readonly IPlcIoService _ioService;
    private readonly ILogger<BatteryStationService> _logger;

    private const int CylinderTimeout = 3000;
    private const int LaserThreshold = 5000; // 雷射 < 5000 = 有料

    // ========================================
    // 主軌道進出料 IO 定義
    // ========================================

    // 輸入 (EM5000)
    private static readonly (string Em, int Bit) IN_緩衝進料滿料 = ("EM5000", 5);   // IN6
    private static readonly (string Em, int Bit) IN_緩衝進料到位 = ("EM5000", 6);   // IN7
    private static readonly (string Em, int Bit) IN_Buffer擋上位 = ("EM5000", 7);   // IN8
    private static readonly (string Em, int Bit) IN_Buffer擋下位 = ("EM5000", 8);   // IN9
    private static readonly (string Em, int Bit) IN_進料到位 = ("EM5000", 9);       // IN10
    private static readonly (string Em, int Bit) IN_頂升上位 = ("EM5000", 10);      // IN11
    private static readonly (string Em, int Bit) IN_頂升下位 = ("EM5000", 11);      // IN12
    private static readonly (string Em, int Bit) IN_出料擋上位 = ("EM5000", 12);    // IN13
    private static readonly (string Em, int Bit) IN_出料擋下位 = ("EM5000", 13);    // IN14
    private static readonly (string Em, int Bit) IN_出料檢知 = ("EM5000", 14);      // IN15
    private static readonly (string Em, int Bit) IN_底蓋有料 = ("EM5000", 15);      // IN16

    // 輸出 (EM5100)
    private static readonly (string Em, int Bit) OUT_Buffer擋開 = ("EM5100", 6);    // OUT7
    private static readonly (string Em, int Bit) OUT_Buffer擋下 = ("EM5100", 7);    // OUT8
    private static readonly (string Em, int Bit) OUT_頂升上 = ("EM5100", 8);        // OUT9
    private static readonly (string Em, int Bit) OUT_頂升下 = ("EM5100", 9);        // OUT10
    private static readonly (string Em, int Bit) OUT_出料擋上 = ("EM5100", 10);     // OUT11
    private static readonly (string Em, int Bit) OUT_出料擋下 = ("EM5100", 11);     // OUT12

    // ========================================
    // 供料機 IO 定義
    // ========================================

    // 輸入 (EM5001, EM5003)
    private static readonly (string Em, int Bit) IN_輸送帶有料 = ("EM5001", 7);     // IN24
    private static readonly (string Em, int Bit) IN_缺料檢知 = ("EM5001", 8);      // IN25
    private static readonly (string Em, int Bit) IN_到位檢知 = ("EM5001", 9);      // IN26
    private static readonly (string Em, int Bit) IN_上頂上位 = ("EM5001", 10);     // IN27
    private static readonly (string Em, int Bit) IN_上頂下位 = ("EM5001", 11);     // IN28
    private static readonly (string Em, int Bit) IN_阻擋前位 = ("EM5001", 12);     // IN29
    private static readonly (string Em, int Bit) IN_阻擋後位 = ("EM5001", 13);     // IN30
    // 下層出料阻擋 (EM5003 bits 1-2)
    private static readonly (string Em, int Bit) IN_下層阻擋上位 = ("EM5003", 1);  // IN50
    private static readonly (string Em, int Bit) IN_下層阻擋下位 = ("EM5003", 2);  // IN51

    // 下層升降電梯 (EM5003 bits 8-11)
    private static readonly (string Em, int Bit) IN_電梯上位 = ("EM5003", 8);      // IN57
    private static readonly (string Em, int Bit) IN_電梯下位 = ("EM5003", 9);      // IN58
    private static readonly (string Em, int Bit) IN_電梯下位有料 = ("EM5003", 10); // IN59
    private static readonly (string Em, int Bit) IN_電梯上位有料 = ("EM5003", 11); // IN60

    private static readonly (string Em, int Bit) IN_推大前位 = ("EM5003", 12);     // IN61
    private static readonly (string Em, int Bit) IN_側推前位 = ("EM5003", 13);     // IN62

    // 輸出 (EM5101, EM5103)
    private static readonly (string Em, int Bit) OUT_阻擋前 = ("EM5101", 6);       // OUT23
    private static readonly (string Em, int Bit) OUT_阻擋後 = ("EM5101", 7);       // OUT24
    private static readonly (string Em, int Bit) OUT_上頂上 = ("EM5101", 8);       // OUT25
    private static readonly (string Em, int Bit) OUT_上頂下 = ("EM5101", 9);       // OUT26
    private static readonly (string Em, int Bit) OUT_輸送帶 = ("EM5101", 10);      // OUT27
    private static readonly (string Em, int Bit) OUT_振動盤 = ("EM5101", 11);      // OUT28
    // 下層出料阻擋 輸出 (EM5103 bits 0-1)
    private static readonly (string Em, int Bit) OUT_下層阻擋上 = ("EM5103", 0);   // OUT49
    private static readonly (string Em, int Bit) OUT_下層阻擋下 = ("EM5103", 1);   // OUT50

    // 下層升降電梯 輸出 (EM5103 bits 6-7)
    private static readonly (string Em, int Bit) OUT_電梯上 = ("EM5103", 6);       // OUT55
    private static readonly (string Em, int Bit) OUT_電梯下 = ("EM5103", 7);       // OUT56

    private static readonly (string Em, int Bit) OUT_推大開 = ("EM5103", 8);       // OUT57
    private static readonly (string Em, int Bit) OUT_側推開 = ("EM5103", 9);       // OUT58

    // ========================================
    // 工位一：解鎖氣缸 IO 定義
    // ========================================

    private static readonly (string Em, int Bit) IN_工位一解鎖前位 = ("EM5004", 0);  // IN65
    private static readonly (string Em, int Bit) IN_工位一解鎖後位 = ("EM5004", 1);  // IN66
    private static readonly (string Em, int Bit) OUT_工位一解鎖開 = ("EM5104", 0);   // OUT65
    private static readonly (string Em, int Bit) OUT_工位一解鎖閉 = ("EM5104", 1);   // OUT66

    // ========================================
    // 工位二：螺絲鎖附 IO 定義
    // ========================================

    private static readonly (string Em, int Bit) IN_螺絲真空 = ("EM5002", 0);       // IN33
    private static readonly (string Em, int Bit) IN_螺絲Y前位 = ("EM5002", 7);     // IN40
    private static readonly (string Em, int Bit) IN_螺絲Y後位 = ("EM5002", 8);     // IN41
    private static readonly (string Em, int Bit) IN_螺絲Z上位 = ("EM5002", 9);     // IN42
    private static readonly (string Em, int Bit) IN_螺絲Z下位 = ("EM5002", 10);    // IN43
    private static readonly (string Em, int Bit) IN_工位二套位前 = ("EM5004", 2);   // IN67
    private static readonly (string Em, int Bit) IN_工位二套位後 = ("EM5004", 3);   // IN68

    private static readonly (string Em, int Bit) OUT_螺絲真空 = ("EM5102", 0);      // OUT33
    private static readonly (string Em, int Bit) OUT_螺絲機Start = ("EM5102", 4);   // OUT37
    private static readonly (string Em, int Bit) OUT_螺絲Y開 = ("EM5102", 6);      // OUT39
    private static readonly (string Em, int Bit) OUT_螺絲Y閉 = ("EM5102", 7);      // OUT40
    private static readonly (string Em, int Bit) OUT_螺絲Z上 = ("EM5102", 8);      // OUT41
    private static readonly (string Em, int Bit) OUT_螺絲Z下 = ("EM5102", 9);      // OUT42
    private static readonly (string Em, int Bit) OUT_工位二套位開 = ("EM5104", 2);  // OUT67
    private static readonly (string Em, int Bit) OUT_工位二套位閉 = ("EM5104", 3);  // OUT68

    // ========================================
    // 工位三：PLC 握手 + 解鎖氣缸 IO 定義
    // ========================================

    private static readonly (string Em, int Bit) IN_工位三解鎖前位 = ("EM5004", 4); // IN69
    private static readonly (string Em, int Bit) IN_工位三解鎖後位 = ("EM5004", 5); // IN70
    private static readonly (string Em, int Bit) OUT_工位三解鎖開 = ("EM5104", 4);  // OUT69
    private static readonly (string Em, int Bit) OUT_工位三解鎖閉 = ("EM5104", 5);  // OUT70

    // EM5230/EM5240 握手
    private static readonly (string Em, int Bit) IN_PLC_Ready = ("EM5230", 0);
    private static readonly (string Em, int Bit) IN_PLC_取料完成 = ("EM5230", 1);
    private static readonly (string Em, int Bit) OUT_通知可取料 = ("EM5240", 0);

    // ========================================
    // 取料旋轉 IO 定義（18步）
    // ========================================

    // 旋轉區 (EM5004 bits 6-11)
    private static readonly (string Em, int Bit) IN_側推前位R = ("EM5004", 6);      // IN71
    private static readonly (string Em, int Bit) IN_側推後位R = ("EM5004", 7);      // IN72
    private static readonly (string Em, int Bit) IN_旋轉原位 = ("EM5004", 8);      // IN73
    private static readonly (string Em, int Bit) IN_旋轉到位 = ("EM5004", 9);      // IN74
    private static readonly (string Em, int Bit) IN_頂升上位R = ("EM5004", 10);     // IN75
    private static readonly (string Em, int Bit) IN_頂升下位R = ("EM5004", 11);     // IN76

    // 取料區 (EM5004 bits 12-15, EM5005 bits 0-2)
    private static readonly (string Em, int Bit) IN_Y前位 = ("EM5004", 12);        // IN77
    private static readonly (string Em, int Bit) IN_Y後位 = ("EM5004", 13);        // IN78
    private static readonly (string Em, int Bit) IN_Z上位 = ("EM5004", 14);        // IN79
    private static readonly (string Em, int Bit) IN_Z下位 = ("EM5004", 15);        // IN80
    private static readonly (string Em, int Bit) IN_真空檢知 = ("EM5005", 0);      // IN81
    private static readonly (string Em, int Bit) IN_原位有料 = ("EM5005", 1);      // IN82
    private static readonly (string Em, int Bit) IN_到位有料 = ("EM5005", 2);      // IN83

    // 旋轉區輸出 (EM5104 bits 6-11)
    private static readonly (string Em, int Bit) OUT_側推前R = ("EM5104", 6);       // OUT71
    private static readonly (string Em, int Bit) OUT_側推後R = ("EM5104", 7);       // OUT72
    private static readonly (string Em, int Bit) OUT_旋轉原位 = ("EM5104", 8);     // OUT73
    private static readonly (string Em, int Bit) OUT_旋轉到位 = ("EM5104", 9);     // OUT74
    private static readonly (string Em, int Bit) OUT_頂升上R = ("EM5104", 10);     // OUT75
    private static readonly (string Em, int Bit) OUT_頂升下R = ("EM5104", 11);     // OUT76

    // 取料區輸出 (EM5104 bits 12-15, EM5105 bits 0-1)
    private static readonly (string Em, int Bit) OUT_Y前 = ("EM5104", 12);         // OUT77
    private static readonly (string Em, int Bit) OUT_Y後 = ("EM5104", 13);         // OUT78
    private static readonly (string Em, int Bit) OUT_Z上 = ("EM5104", 14);         // OUT79
    private static readonly (string Em, int Bit) OUT_Z下 = ("EM5104", 15);         // OUT80
    private static readonly (string Em, int Bit) OUT_真空吸 = ("EM5105", 0);       // OUT81
    private static readonly (string Em, int Bit) OUT_真空破 = ("EM5105", 1);       // OUT82

    // ========================================
    // 安全 IO
    // ========================================

    private static readonly (string Em, int Bit) IN_緊急停止 = ("EM5002", 0);
    private static readonly (string Em, int Bit) IN_安全門 = ("EM5002", 1);

    public BatteryStationService(
        SimplePlcController plc,
        IPlcIoService ioService,
        ILogger<BatteryStationService> logger)
    {
        _plc = plc;
        _ioService = ioService;
        _logger = logger;
    }

    // ========================================
    // 安全檢查
    // ========================================

    public async Task<bool> IsEmergencyStopAsync(CancellationToken ct) => await ReadInputAsync(IN_緊急停止);
    public async Task<bool> IsSafetyDoorOpenAsync(CancellationToken ct) => await ReadInputAsync(IN_安全門);
    public Task<bool> IsPlcConnectedAsync(CancellationToken ct) => Task.FromResult(_plc.IsConnected);

    // ========================================
    // 主軌道進出料
    // ========================================

    public async Task<CylinderResult> BufferBlockUpAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_Buffer擋開, OUT_Buffer擋下, IN_Buffer擋下位, IN_Buffer擋上位, ErrorCode.E1101, ct);
    }

    public async Task<CylinderResult> BufferBlockDownAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_Buffer擋下, OUT_Buffer擋開, IN_Buffer擋上位, IN_Buffer擋下位, ErrorCode.E1103, ct);
    }

    public async Task<CylinderResult> OutfeedBlockUpAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_出料擋上, OUT_出料擋下, IN_出料擋下位, IN_出料擋上位, ErrorCode.E1102, ct);
    }

    public async Task<CylinderResult> OutfeedBlockDownAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_出料擋下, OUT_出料擋上, IN_出料擋上位, IN_出料擋下位, ErrorCode.E1113, ct);
    }

    public async Task<CylinderResult> LiftUpAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_頂升上, OUT_頂升下, IN_頂升下位, IN_頂升上位, ErrorCode.E1106, ct);
    }

    public async Task<CylinderResult> LiftDownAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_頂升下, OUT_頂升上, IN_頂升上位, IN_頂升下位, ErrorCode.E1112, ct);
    }

    public async Task<bool> WaitBufferMaterialAsync(int timeoutMs, CancellationToken ct)
    {
        return await WaitForSignalAsync(IN_緩衝進料到位, true, timeoutMs, ct);
    }

    public async Task<bool> WaitInfeedArrivalAsync(int timeoutMs, CancellationToken ct)
    {
        return await WaitForSignalAsync(IN_進料到位, true, timeoutMs, ct);
    }

    public async Task<bool> WaitOutfeedCompleteAsync(int timeoutMs, CancellationToken ct)
    {
        return await WaitForSignalAsync(IN_出料檢知, true, timeoutMs, ct);
    }

    public async Task<bool> HasBottomCoverAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_底蓋有料);
    }

    // ========================================
    // 下層出料阻擋 + 回流電梯
    // ========================================

    public async Task<CylinderResult> LowerBlockUpAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_下層阻擋上, OUT_下層阻擋下, IN_下層阻擋下位, IN_下層阻擋上位, ErrorCode.E1130, ct);
    }

    public async Task<CylinderResult> LowerBlockDownAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_下層阻擋下, OUT_下層阻擋上, IN_下層阻擋上位, IN_下層阻擋下位, ErrorCode.E1131, ct);
    }

    public async Task<CylinderResult> ElevatorUpAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_電梯上, OUT_電梯下, IN_電梯下位, IN_電梯上位, ErrorCode.E1132, ct);
    }

    public async Task<CylinderResult> ElevatorDownAsync(CancellationToken ct)
    {
        return await ExecuteCylinderAsync(OUT_電梯下, OUT_電梯上, IN_電梯上位, IN_電梯下位, ErrorCode.E1133, ct);
    }

    public async Task<bool> IsElevatorAtTopAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_電梯上位);
    }

    public async Task<bool> WaitElevatorTopMaterialAsync(int timeoutMs, CancellationToken ct)
    {
        return await WaitForSignalAsync(IN_電梯上位有料, true, timeoutMs, ct);
    }

    public async Task<bool> WaitElevatorBottomMaterialAsync(int timeoutMs, CancellationToken ct)
    {
        return await WaitForSignalAsync(IN_電梯下位有料, true, timeoutMs, ct);
    }

    // ========================================
    // 供料機 IO
    // ========================================

    public async Task<bool> IsFeederFullAsync(CancellationToken ct)
    {
        var in25 = await ReadInputAsync(IN_缺料檢知);
        var in26 = await ReadInputAsync(IN_到位檢知);
        return in25 && in26;
    }

    public async Task<bool> IsFeederConveyorHasMaterialAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_輸送帶有料);
    }

    public async Task<bool> IsFeederArrivedAsync(CancellationToken ct)
    {
        return await ReadInputAsync(IN_到位檢知);
    }

    public async Task FeedStartAsync(CancellationToken ct)
    {
        await WriteOutputAsync(OUT_輸送帶, true);
        await WriteOutputAsync(OUT_振動盤, true);
        _logger.LogDebug("[供料機] 送料啟動 OUT27+OUT28 ON");
    }

    public async Task FeedStopAsync(CancellationToken ct)
    {
        await WriteOutputAsync(OUT_輸送帶, false);
        await WriteOutputAsync(OUT_振動盤, false);
        _logger.LogDebug("[供料機] 送料停止 OUT27+OUT28 OFF");
    }

    public async Task<CylinderResult> FeederLiftUpAsync(CancellationToken ct)
    {
        await WriteOutputAsync(OUT_上頂下, false);
        await WriteOutputAsync(OUT_上頂上, true);
        if (!await WaitForSignalAsync(IN_上頂上位, true, CylinderTimeout, ct))
            return new CylinderResult(false, ErrorCode.E2003);
        return new CylinderResult(true);
    }

    public async Task<CylinderResult> FeederLiftDownAsync(CancellationToken ct)
    {
        await WriteOutputAsync(OUT_上頂上, false);
        await WriteOutputAsync(OUT_上頂下, true);
        if (!await WaitForSignalAsync(IN_上頂下位, true, CylinderTimeout, ct))
            return new CylinderResult(false, ErrorCode.E2003);
        return new CylinderResult(true);
    }

    public async Task<CylinderResult> FeederPushOutAsync(CancellationToken ct)
    {
        _logger.LogDebug("[供料機] 推出...");
        // OUT57 ON / OUT58 OFF（推出）
        await WriteOutputAsync(OUT_側推開, false);
        await WriteOutputAsync(OUT_推大開, true);
        // OUT23 ON / OUT24 OFF（阻擋前進）
        await WriteOutputAsync(OUT_阻擋後, false);
        await WriteOutputAsync(OUT_阻擋前, true);

        // 等待 IN61+IN29 ON
        var deadline = DateTime.Now.AddMilliseconds(CylinderTimeout);
        while (DateTime.Now < deadline)
        {
            ct.ThrowIfCancellationRequested();
            var in61 = await ReadInputAsync(IN_推大前位);
            var in29 = await ReadInputAsync(IN_阻擋前位);
            if (in61 && in29)
            {
                _logger.LogDebug("[供料機] 推出完成");
                return new CylinderResult(true);
            }
            await Task.Delay(50, ct);
        }

        _logger.LogWarning("[供料機] 推出逾時");
        return new CylinderResult(false, ErrorCode.E2001);
    }

    public async Task<CylinderResult> FeederRetractAsync(CancellationToken ct)
    {
        _logger.LogDebug("[供料機] 收回...");
        // OUT57 OFF / OUT58 ON（收回）
        await WriteOutputAsync(OUT_推大開, false);
        await WriteOutputAsync(OUT_側推開, true);
        // OUT23 OFF / OUT24 ON（阻擋後退）
        await WriteOutputAsync(OUT_阻擋前, false);
        await WriteOutputAsync(OUT_阻擋後, true);

        // 等待收回確認
        if (!await WaitForSignalAsync(IN_側推前位, true, CylinderTimeout, ct))
        {
            _logger.LogWarning("[供料機] 收回逾時");
            return new CylinderResult(false, ErrorCode.E2002);
        }

        _logger.LogDebug("[供料機] 收回完成");
        return new CylinderResult(true);
    }

    public async Task<bool> IsFeederPushedOutAsync(CancellationToken ct)
    {
        var in61 = await ReadInputAsync(IN_推大前位);
        var in29 = await ReadInputAsync(IN_阻擋前位);
        return in61 && in29;
    }

    // ========================================
    // 工位一：解鎖氣缸
    // ========================================

    public async Task<CylinderResult> Station1UnlockOpenAsync(CancellationToken ct)
    {
        _logger.LogDebug("[工位一] 解鎖氣缸開...");
        return await ExecuteCylinderAsync(OUT_工位一解鎖開, OUT_工位一解鎖閉, IN_工位一解鎖後位, IN_工位一解鎖前位, ErrorCode.E3150, ct);
    }

    public async Task<CylinderResult> Station1UnlockCloseAsync(CancellationToken ct)
    {
        _logger.LogDebug("[工位一] 解鎖氣缸閉...");
        return await ExecuteCylinderAsync(OUT_工位一解鎖閉, OUT_工位一解鎖開, IN_工位一解鎖前位, IN_工位一解鎖後位, ErrorCode.E3151, ct);
    }

    // ========================================
    // 工位一：取料旋轉 18 步（依照 project_pick_rotate_flow.md）
    // ========================================

    /// <summary>
    /// 取料旋轉 Step 1~14：把料從流水線移到手臂可取位置
    /// 執行完後暫停，等手臂 Get_Put_Deke 取走再呼叫 Phase2
    /// </summary>
    public async Task<StepResult> ExecutePickRotatePhase1Async(CancellationToken ct)
    {
        _logger.LogInformation("[取料旋轉] Phase1 開始（Step 1~14）...");

        // === Phase A：取料 (Step 1-4) ===

        // Step 1: Z軸下降 (OUT80 ON → IN80 ON)
        if (!await ExecuteStepAsync(OUT_Z下, OUT_Z上, IN_Z下位, ct))
            return StepResult.Fail(ErrorCode.E3101, 1);

        // Step 2: 真空吸 (OUT81 ON → IN81 ON)
        await WriteOutputAsync(OUT_真空吸, true);
        if (!await WaitForSignalAsync(IN_真空檢知, true, CylinderTimeout, ct))
            return StepResult.Fail(ErrorCode.E3102, 2);

        // Step 3: Z軸上升 (OUT79 ON → IN79 ON)
        if (!await ExecuteStepAsync(OUT_Z上, OUT_Z下, IN_Z上位, ct))
            return StepResult.Fail(ErrorCode.E3103, 3);

        // Step 4: Y軸後退到旋轉區 (OUT78 ON → IN78 ON)
        if (!await ExecuteStepAsync(OUT_Y後, OUT_Y前, IN_Y後位, ct))
            return StepResult.Fail(ErrorCode.E3104, 4);

        // === Phase B：放料到旋轉區 (Step 5-10) ===

        // Step 5: Z軸下降 (OUT80 ON → IN80+IN82 ON)
        if (!await ExecuteStepAsync(OUT_Z下, OUT_Z上, IN_Z下位, ct))
            return StepResult.Fail(ErrorCode.E3105, 5);
        // 額外確認 IN82 (原位有料)
       // if (!await WaitForSignalAsync(IN_原位有料, true, CylinderTimeout, ct))
         //   return StepResult.Fail(ErrorCode.E3105, 5);

        // Step 6: 旋轉區側推後退 (OUT72 ON → IN72 ON)
        if (!await ExecuteStepAsync(OUT_側推後R, OUT_側推前R, IN_側推後位R, ct))
            return StepResult.Fail(ErrorCode.E3106, 6);

        // Step 7: 關閉真空 (OUT81 OFF → IN81 OFF)
        await WriteOutputAsync(OUT_真空吸, false);
        if (!await WaitForSignalAsync(IN_真空檢知, false, CylinderTimeout, ct))
            return StepResult.Fail(ErrorCode.E3107, 7);

        // Step 8: 破真空脈衝 (OUT82 ON → 200ms → OUT82 OFF)
        await WriteOutputAsync(OUT_真空破, true);
        await Task.Delay(200, ct);
        await WriteOutputAsync(OUT_真空破, false);

        // Step 9: Z軸上升 (OUT79 ON → IN79 ON)
        if (!await ExecuteStepAsync(OUT_Z上, OUT_Z下, IN_Z上位, ct))
            return StepResult.Fail(ErrorCode.E3109, 9);

        // Step 10: Y軸前進復位 (OUT77 ON → IN77 ON)
        if (!await ExecuteStepAsync(OUT_Y前, OUT_Y後, IN_Y前位, ct))
            return StepResult.Fail(ErrorCode.E3110, 10);

        // === Phase C：旋轉翻面 (Step 11-14) ===

        // Step 11: 旋轉到位 (OUT74 ON → IN74 ON)
        if (!await ExecuteStepAsync(OUT_旋轉到位, OUT_旋轉原位, IN_旋轉到位, ct))
            return StepResult.Fail(ErrorCode.E3111, 11);

        // Step 12: 檢查到位有料 (IN83 ON)
        //if (!await WaitForSignalAsync(IN_到位有料, true, CylinderTimeout, ct))
           // return StepResult.Fail(ErrorCode.E3112, 12);

        // Step 13: 側推前進 (OUT71 ON → IN71 ON)
        if (!await ExecuteStepAsync(OUT_側推前R, OUT_側推後R, IN_側推前位R, ct))
            return StepResult.Fail(ErrorCode.E3113, 13);

        // Step 14: 頂升上升 (OUT75 ON → IN75 ON)
        if (!await ExecuteStepAsync(OUT_頂升上R, OUT_頂升下R, IN_頂升上位R, ct))
            return StepResult.Fail(ErrorCode.E3114, 14);

        _logger.LogInformation("[取料旋轉] Phase1 完成（Step 1~14），料已在手臂可取位置");
        return StepResult.Ok();
    }

    /// <summary>
    /// 取料旋轉 Step 15~18：手臂取走產品後復位
    /// 前置條件：手臂 Get_Put_Deke 已完成
    /// </summary>
    public async Task<StepResult> ExecutePickRotatePhase2Async(CancellationToken ct)
    {
        _logger.LogInformation("[取料旋轉] Phase2 開始（Step 15~18）...");

        // Step 15: 頂升下降 (OUT76 ON → IN76 ON)
        if (!await ExecuteStepAsync(OUT_頂升下R, OUT_頂升上R, IN_頂升下位R, ct))
            return StepResult.Fail(ErrorCode.E3115, 15);

        // Step 16: 確認到位有料解除 (IN83 OFF)
        //if (!await WaitForSignalAsync(IN_到位有料, false, CylinderTimeout, ct))
        //    return StepResult.Fail(ErrorCode.E3116, 16);

        // Step 17: 旋轉回原位 (OUT73 ON → IN73 ON)
        if (!await ExecuteStepAsync(OUT_旋轉原位, OUT_旋轉到位, IN_旋轉原位, ct))
            return StepResult.Fail(ErrorCode.E3117, 17);

        // Step 18: 確認原位有料解除 (IN82 OFF)
        if (!await WaitForSignalAsync(IN_原位有料, false, CylinderTimeout, ct))
            return StepResult.Fail(ErrorCode.E3118, 18);

        _logger.LogInformation("[取料旋轉] Phase2 完成（Step 15~18），復位完成");
        return StepResult.Ok();
    }

    // ========================================
    // 工位二：螺絲鎖附 13 步（依照 project_station2_screw_flow.md）
    // ========================================

    public async Task<StepResult> ExecuteScrewFasteningAsync(CancellationToken ct)
    {
        _logger.LogInformation("[螺絲鎖附] 開始 13 步...");

        // Step 1: 套位氣缸夾住 (OUT67 ON / OUT68 OFF → IN67 ON)
        if (!await ExecuteStepAsync(OUT_工位二套位開, OUT_工位二套位閉, IN_工位二套位前, ct))
            return StepResult.Fail(ErrorCode.E3201, 1);

        // Step 2: 吸嘴真空開 (OUT33 ON)
        await WriteOutputAsync(OUT_螺絲真空, true);

        // Step 3: Z軸下降取螺絲 (OUT42 ON / OUT41 OFF → IN43 ON)
        if (!await ExecuteStepAsync(OUT_螺絲Z下, OUT_螺絲Z上, IN_螺絲Z下位, ct))
            return StepResult.Fail(ErrorCode.E3203, 3);

        // Step 4: Z軸上升帶螺絲 (OUT41 ON / OUT42 OFF → IN42 ON)
        if (!await ExecuteStepAsync(OUT_螺絲Z上, OUT_螺絲Z下, IN_螺絲Z上位, ct))
            return StepResult.Fail(ErrorCode.E3204, 4);

        // Step 5: 確認吸到螺絲 (IN33 ON，1秒判斷，重試3次)
        var screwPickSuccess = false;
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            if (await WaitForSignalAsync(IN_螺絲真空, true, 1000, ct))
            {
                screwPickSuccess = true;
                break;
            }

            _logger.LogWarning("[螺絲鎖附] Step 5 取螺絲失敗，第 {Attempt}/3 次重試", attempt);

            if (attempt < 3)
            {
                // 重新取料：回 Step 3→4→5
                if (!await ExecuteStepAsync(OUT_螺絲Z下, OUT_螺絲Z上, IN_螺絲Z下位, ct))
                    return StepResult.Fail(ErrorCode.E3203, 3);
                if (!await ExecuteStepAsync(OUT_螺絲Z上, OUT_螺絲Z下, IN_螺絲Z上位, ct))
                    return StepResult.Fail(ErrorCode.E3204, 4);
            }
        }
        if (!screwPickSuccess)
            return StepResult.Fail(ErrorCode.E3205, 5);

        // Step 6: Y軸前進 (OUT39 ON / OUT40 OFF → IN40 ON)
        if (!await ExecuteStepAsync(OUT_螺絲Y開, OUT_螺絲Y閉, IN_螺絲Y前位, ct))
            return StepResult.Fail(ErrorCode.E3206, 6);

        // Step 7: 啟動螺絲機 (OUT37 ON)
        await WriteOutputAsync(OUT_螺絲機Start, true);

        // Step 8: Z軸下降鎖螺絲 (OUT42 ON / OUT41 OFF → IN43 ON)
        if (!await ExecuteStepAsync(OUT_螺絲Z下, OUT_螺絲Z上, IN_螺絲Z下位, ct))
            return StepResult.Fail(ErrorCode.E3208, 8);

        // Step 9: 等待 3 秒（鎖附完成）
        await Task.Delay(3000, ct);

        // Step 10: 停止螺絲機 (OUT37 OFF)
        await WriteOutputAsync(OUT_螺絲機Start, false);

        // Step 11: Z軸上升 (OUT41 ON / OUT42 OFF → IN42 ON)
        if (!await ExecuteStepAsync(OUT_螺絲Z上, OUT_螺絲Z下, IN_螺絲Z上位, ct))
            return StepResult.Fail(ErrorCode.E3211, 11);

        // Step 12: Y軸後退 (OUT40 ON / OUT39 OFF → IN41 ON)
        if (!await ExecuteStepAsync(OUT_螺絲Y閉, OUT_螺絲Y開, IN_螺絲Y後位, ct))
            return StepResult.Fail(ErrorCode.E3212, 12);

        // Step 13: 套位氣缸釋放 (OUT68 ON / OUT67 OFF → IN68 ON)
        if (!await ExecuteStepAsync(OUT_工位二套位閉, OUT_工位二套位開, IN_工位二套位後, ct))
            return StepResult.Fail(ErrorCode.E3213, 13);

        // 關閉真空
        await WriteOutputAsync(OUT_螺絲真空, false);

        _logger.LogInformation("[螺絲鎖附] 13 步完成");
        return StepResult.Ok();
    }

    // ========================================
    // 工位三：PLC 握手取料 6 步（依照 project_station3_plc_handshake.md）
    // ========================================

    public async Task<StepResult> ExecutePlcHandshakeAsync(CancellationToken ct)
    {
        _logger.LogInformation("[PLC握手] 開始 6 步...");

        // Step 1: 確認 PLC Ready (EM5230.0 = ON)
        if (!await WaitForFeederSignalAsync(IN_PLC_Ready, true, 30000, ct))
            return StepResult.Fail(ErrorCode.E3301, 1);

        // Step 2: 解鎖氣缸前進 (OUT69 ON / OUT70 OFF → IN69 ON)
        if (!await ExecuteStepAsync(OUT_工位三解鎖開, OUT_工位三解鎖閉, IN_工位三解鎖前位, ct))
            return StepResult.Fail(ErrorCode.E3302, 2);

        // Step 3: 通知 PLC 可取料 (EM5240.0 = ON)
        await WriteFeederOutputAsync(OUT_通知可取料, true);
        _logger.LogDebug("[PLC握手] 通知可取料 EM5240.0=ON");

        // Step 4: 等待 PLC 取料完成 (EM5230.1 = ON)
        if (!await WaitForFeederSignalAsync(IN_PLC_取料完成, true, 30000, ct))
            return StepResult.Fail(ErrorCode.E3304, 4);

        // Step 5: 關閉通知 (EM5240.0 = OFF)
        await WriteFeederOutputAsync(OUT_通知可取料, false);

        // Step 6: 解鎖氣缸後退 (OUT69 OFF / OUT70 ON → IN70 ON)
        if (!await ExecuteStepAsync(OUT_工位三解鎖閉, OUT_工位三解鎖開, IN_工位三解鎖後位, ct))
            return StepResult.Fail(ErrorCode.E3306, 6);

        _logger.LogInformation("[PLC握手] 6 步完成");
        return StepResult.Ok();
    }

    // ========================================
    // 雷射測距感測器
    // ========================================

    public async Task<int?> ReadLaserSensorAsync(int stationNumber, CancellationToken ct)
    {
        string dmAddress = stationNumber switch
        {
            1 => "DM10401",
            2 => "DM10406",
            3 => "DM10411",
            _ => throw new ArgumentException($"無效的工位編號: {stationNumber}")
        };

        var result = await _plc.ReadEmWordHexStringAsync(dmAddress);
        if (!result.Success)
        {
            _logger.LogWarning("[雷射] 讀取 {DM} 失敗", dmAddress);
            return null;
        }

        if (!int.TryParse(result.HexValue, out int value))
        {
            _logger.LogWarning("[雷射] {DM} 回應格式錯誤: {Raw}", dmAddress, result.HexValue);
            return null;
        }

        _logger.LogDebug("[雷射] 工位{Station} {DM} = {Value}", stationNumber, dmAddress, value);
        return value;
    }

    public async Task<bool> HasMaterialAtStationAsync(int stationNumber, CancellationToken ct)
    {
        var value = await ReadLaserSensorAsync(stationNumber, ct);
        if (value == null) return false;
        return value.Value < LaserThreshold;
    }

    // ========================================
    // 私有輔助方法
    // ========================================

    private async Task<bool> ReadInputAsync((string Em, int Bit) input)
    {
        int inNumber = GetInNumberFromEmBit(input.Em, input.Bit);
        return await _ioService.GetInputAsync(inNumber);
    }

    private async Task WriteOutputAsync((string Em, int Bit) output, bool value)
    {
        int outNumber = GetOutNumberFromEmBit(output.Em, output.Bit);
        var success = await _ioService.SetOutputAsync(outNumber, value);
        if (!success)
        {
            _logger.LogWarning("[PLC] 寫入 OUT{OutNumber} ({Em}.bit{Bit}) = {Value} 失敗",
                outNumber, output.Em, output.Bit, value);
        }
    }

    /// <summary>
    /// 單步氣缸動作（ON/OFF + 等待到位）
    /// </summary>
    private async Task<bool> ExecuteStepAsync(
        (string Em, int Bit) outputOn,
        (string Em, int Bit) outputOff,
        (string Em, int Bit) arriveInput,
        CancellationToken ct)
    {
        await WriteOutputAsync(outputOff, false);
        await WriteOutputAsync(outputOn, true);
        await Task.Delay(500, ct);
        return await WaitForSignalAsync(arriveInput, true, CylinderTimeout, ct);
    }

    private async Task<CylinderResult> ExecuteCylinderAsync(
        (string Em, int Bit) outputOn,
        (string Em, int Bit) outputOff,
        (string Em, int Bit) leaveInput,
        (string Em, int Bit) arriveInput,
        ErrorCode errorCode,
        CancellationToken ct)
    {
        await WriteOutputAsync(outputOff, false);
        await WriteOutputAsync(outputOn, true);

        var deadline = DateTime.Now.AddMilliseconds(CylinderTimeout);
        while (DateTime.Now < deadline)
        {
            ct.ThrowIfCancellationRequested();

            var left = await ReadInputAsync(leaveInput);
            var arrived = await ReadInputAsync(arriveInput);

            if (!left && arrived)
            {
                return new CylinderResult(true);
            }

            await Task.Delay(50, ct);
        }

        _logger.LogWarning("[氣缸] {Em} bit{Bit} 動作逾時，錯誤代碼: {Error}", outputOn.Em, outputOn.Bit, errorCode);
        return new CylinderResult(false, errorCode);
    }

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

        return false;
    }

    // ========================================
    // EM5230/EM5240 直接操作（不在 IPlcIoService 管理範圍）
    // ========================================

    private async Task<bool> ReadFeederInputAsync((string Em, int Bit) input)
    {
        var result = await _plc.ReadEmWordAsync(input.Em);
        if (!result.Success)
        {
            _logger.LogWarning("[PLC直接] 讀取 {Em} 失敗", input.Em);
            return false;
        }

        int bitMask = 1 << input.Bit;
        return (result.Value & bitMask) != 0;
    }

    private async Task<bool> WaitForFeederSignalAsync(
        (string Em, int Bit) input,
        bool expectedValue,
        int timeoutMs,
        CancellationToken ct)
    {
        var deadline = DateTime.Now.AddMilliseconds(timeoutMs);
        while (DateTime.Now < deadline)
        {
            ct.ThrowIfCancellationRequested();
            if (await ReadFeederInputAsync(input) == expectedValue)
                return true;
            await Task.Delay(100, ct);
        }
        return false;
    }

    private async Task WriteFeederOutputAsync((string Em, int Bit) output, bool value)
    {
        var readResult = await _plc.ReadEmWordAsync(output.Em);
        ushort currentValue = (ushort)(readResult.Success ? readResult.Value : 0);

        int bitMask = 1 << output.Bit;
        ushort newValue = value
            ? (ushort)(currentValue | bitMask)
            : (ushort)(currentValue & ~bitMask);

        var success = await _plc.WriteEmWordAsync(output.Em, newValue);
        if (!success)
        {
            _logger.LogWarning("[PLC直接] 寫入 {Em}.bit{Bit} = {Value} 失敗", output.Em, output.Bit, value);
        }
    }

    // ========================================
    // EM 地址轉換
    // ========================================

    private static int GetOutNumberFromEmBit(string em, int bit)
    {
        int wordOffset = em switch
        {
            "EM5100" => 0,
            "EM5101" => 16,
            "EM5102" => 32,
            "EM5103" => 48,
            "EM5104" => 64,
            "EM5105" => 80,
            "EM5106" => 96,
            "EM5107" => 112,
            _ => 0
        };
        return wordOffset + bit + 1;
    }

    private static int GetInNumberFromEmBit(string em, int bit)
    {
        int wordOffset = em switch
        {
            "EM5000" => 0,
            "EM5001" => 16,
            "EM5002" => 32,
            "EM5003" => 48,
            "EM5004" => 64,
            "EM5005" => 80,
            "EM5006" => 96,
            "EM5007" => 112,
            _ => 0
        };
        return wordOffset + bit + 1;
    }
}
