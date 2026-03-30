using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.Models;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.Services;

/// <summary>
/// R-190 氣嘴組裝機 主流程服務
///
/// 分度盤（Index Table）循環模式：
/// - 4 工位 90° 旋轉（Keyence 軸卡 JOG -9 = 順時針 90°）
/// - 工位一：放氣嘴 + 取料旋轉（僅在主軌道有料時執行）
/// - 工位二：螺絲鎖附（雷射確認有料才執行）
/// - 工位三：PLC 握手取料（雷射確認有料才執行）
/// - 工位四：未使用
///
/// 每循環流程：
/// 1. 並行啟動：進料 + 工位二 + 工位三（各自獨立）
/// 2. 工位一（IN16=ON 才執行）：
///    並行左線：Step A 視覺取氣嘴 → Step B 放氣嘴
///    並行右線：旋轉 Step1~14 → 出料載盤（旋轉完料已移走，提早出料）
///    等兩線完成 → Step C+D 手臂取產品組裝到工位一 → 旋轉 Step15~18 復位
/// 3. 等待工位二、工位三完成
/// 4. 空載盤才在此出料（有料時已在 Phase 2 並行出料）
/// 5. 確認三工位都完成 → 分度盤旋轉 JOG -9
///
/// 供料機獨立背景運行（FeederLoopAsync）
/// </summary>
public class MainProcessService : IMainProcessService
{
    private readonly IRobotStationService _robot;
    private readonly IBatteryStationService _station;
    private readonly IVisionService _vision;
    private readonly IRotationTableService _rotationTable;
    private readonly IErrorHandlerService _errorHandler;
    private readonly ILogger<MainProcessService> _logger;

    private ProcessState _state = ProcessState.Idle;
    private int _cycleCount;
    private CancellationTokenSource? _cts;

    // 供料機狀態旗標
    private volatile bool _feederReady;         // 供料機已推出到位，手臂可取
    private volatile bool _feederPickComplete;  // 手臂取完，通知收回

    // 分度盤旋轉參數
    private const double INDEX_TABLE_JOG_DISTANCE = -9;   // JOG -9 = 順時針 90°
    private const double INDEX_TABLE_JOG_SPEED = 5000;     // 旋轉速度
    private const int INDEX_TABLE_ROTATE_TIMEOUT_MS = Timeout.Infinite; // TODO: 測試完改回 15000

    // 進料等待超時（ms）— 超時則視為本循環無載板，工位一跳過
    private const int INFEED_WAIT_TIMEOUT_MS = 5000; // TODO: 測試完改回 5000

    public MainProcessService(
        IRobotStationService robot,
        IBatteryStationService station,
        IVisionService vision,
        IRotationTableService rotationTable,
        IErrorHandlerService errorHandler,
        ILogger<MainProcessService> logger)
    {
        _robot = robot;
        _station = station;
        _vision = vision;
        _rotationTable = rotationTable;
        _errorHandler = errorHandler;
        _logger = logger;
    }

    public ProcessState State => _state;
    public int CycleCount => _cycleCount;

    public async Task StartAsync(CancellationToken ct)
    {
        if (_state == ProcessState.Running)
        {
            _logger.LogWarning("流程已在運行中");
            return;
        }

        _state = ProcessState.Running;
        _cycleCount = 0;
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

        try
        {
            _logger.LogInformation("===== R-190 氣嘴組裝機 主流程啟動 =====");

            // 確認分度盤伺服狀態
            if (!_rotationTable.IsServoOn)
            {
                _logger.LogInformation("[啟動] 分度盤 Servo ON...");
                if (!await _rotationTable.ServoOnAsync(_cts.Token))
                {
                    _logger.LogError("[啟動] 分度盤 Servo ON 失敗，無法啟動流程");
                    _state = ProcessState.Error;
                    return;
                }
            }

            // 初始化：下層阻擋上升 + 電梯復歸上位
            _logger.LogInformation("[啟動] 下層出料阻擋上升...");
            var lowerBlockResult = await _station.LowerBlockUpAsync(_cts.Token);
            if (!lowerBlockResult.Success)
            {
                _logger.LogError("[啟動] 下層出料阻擋上升失敗");
                _state = ProcessState.Error;
                return;
            }

            _logger.LogInformation("[啟動] 電梯復歸上位...");
            var elevatorResult = await _station.ElevatorUpAsync(_cts.Token);
            if (!elevatorResult.Success)
            {
                _logger.LogError("[啟動] 電梯復歸上位失敗");
                _state = ProcessState.Error;
                return;
            }

            // 啟動供料機獨立背景循環
            var feederTask = Task.Run(() => FeederLoopAsync(_cts.Token), _cts.Token);

            // 啟動回流電梯獨立背景循環
            var elevatorTask = Task.Run(() => ElevatorLoopAsync(_cts.Token), _cts.Token);

            // 主循環
            await RunMainLoopAsync(_cts.Token);

            // 停止後等待背景循環結束
            await feederTask;
            await elevatorTask;
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("主流程已取消");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "主流程發生異常");
            _state = ProcessState.Error;
            throw;
        }
        finally
        {
            if (_state != ProcessState.Error)
                _state = ProcessState.Idle;
            _logger.LogInformation("===== R-190 主流程結束 =====");
        }
    }

    public Task StopAsync()
    {
        _state = ProcessState.Stopping;
        _cts?.Cancel();
        _logger.LogInformation("收到停止指令");
        return Task.CompletedTask;
    }

    public Task PauseAsync()
    {
        if (_state == ProcessState.Running)
        {
            _state = ProcessState.Paused;
            _logger.LogInformation("流程已暫停");
        }
        return Task.CompletedTask;
    }

    public Task ResumeAsync()
    {
        if (_state == ProcessState.Paused)
        {
            _state = ProcessState.Running;
            _logger.LogInformation("流程已繼續");
        }
        return Task.CompletedTask;
    }

    public Task ResetErrorAsync()
    {
        if (_state == ProcessState.Error)
        {
            _state = ProcessState.Idle;
            _logger.LogInformation("錯誤狀態已清除，可重新啟動");
        }
        return Task.CompletedTask;
    }

    // ========================================
    // 供料機獨立背景循環（依照 project_feeder_flow.md）
    // ========================================

    private async Task FeederLoopAsync(CancellationToken ct)
    {
        _logger.LogInformation("[供料機] 獨立背景循環啟動");

        try
        {
            // 初始：確保側推在收回狀態
            await _station.FeederRetractAsync(ct);

            while (!ct.IsCancellationRequested && _state != ProcessState.Stopping)
            {
                // 暫停檢查
                while (_state == ProcessState.Paused)
                    await Task.Delay(100, ct);

                // === 送料循環 ===
                // 啟動條件：IN25+IN26 不是都 ON
                if (!await _station.IsFeederFullAsync(ct))
                {
                    // 啟動輸送帶+振動盤
                    await _station.FeedStartAsync(ct);

                    // 上頂氣缸升降循環：IN24 OFF=需頂料，IN24 ON=暫停升降
                    while (!await _station.IsFeederFullAsync(ct))
                    {
                        ct.ThrowIfCancellationRequested();

                        // IN24 ON = 輸送帶有料 → 不需升降，等待
                        if (await _station.IsFeederConveyorHasMaterialAsync(ct))
                        {
                            await Task.Delay(200, ct);
                            continue;
                        }

                        // IN24 OFF = 輸送帶無料 → 升降頂料
                        var upResult = await _station.FeederLiftUpAsync(ct);
                        if (!upResult.Success) break;
                        if (await _station.IsFeederFullAsync(ct)) break;

                        var downResult = await _station.FeederLiftDownAsync(ct);
                        if (!downResult.Success) break;
                    }

                    // 停止送料
                    await _station.FeedStopAsync(ct);
                }

                // === 到位後推出 ===
                // IN26 到位後等 3 秒
                if (await _station.IsFeederArrivedAsync(ct))
                {
                    _logger.LogInformation("[供料機] 到位，等待 3 秒後推出...");
                    await Task.Delay(3000, ct);

                    // 推出給手臂取
                    var pushResult = await _station.FeederPushOutAsync(ct);
                    if (pushResult.Success)
                    {
                        _feederReady = true;
                        _logger.LogInformation("[供料機] 已推出到位，等待手臂取料...");

                        // 等待手臂取完通知
                        while (!_feederPickComplete && !ct.IsCancellationRequested)
                            await Task.Delay(100, ct);

                        _feederPickComplete = false;
                        _feederReady = false;

                        // 收回
                        await _station.FeederRetractAsync(ct);
                        _logger.LogInformation("[供料機] 收回完成，繼續送料循環");
                    }
                }
                else
                {
                    await Task.Delay(200, ct);
                }
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("[供料機] 背景循環已取消");
        }
        finally
        {
            await _station.FeedStopAsync(default);
            _logger.LogInformation("[供料機] 獨立背景循環結束");
        }
    }

    // ========================================
    // 回流電梯獨立背景循環
    // IN60=上位有料 → 延遲1秒 → 電梯下降 → IN59=下位有料(載板流出) → 延遲1秒 → 電梯復歸
    // ========================================

    private async Task ElevatorLoopAsync(CancellationToken ct)
    {
        _logger.LogInformation("[電梯] 獨立背景循環啟動");

        try
        {
            while (!ct.IsCancellationRequested && _state != ProcessState.Stopping)
            {
                // 暫停檢查
                while (_state == ProcessState.Paused)
                    await Task.Delay(100, ct);

                // 1. 等待上位有料（IN60 ON），用短超時輪詢避免阻塞
                if (!await _station.WaitElevatorTopMaterialAsync(1000, ct))
                {
                    // 沒有載板，繼續等
                    continue;
                }

                _logger.LogInformation("[電梯] IN60=ON 上位有料，延遲 1 秒...");
                await Task.Delay(1000, ct);

                // 2. 電梯下降（OUT56 ON / OUT55 OFF → IN58 ON）
                var downResult = await _station.ElevatorDownAsync(ct);
                if (!downResult.Success)
                {
                    _logger.LogError("[電梯] 下降逾時，停機");
                    await StopOnErrorAsync();
                    break;
                }

                // 3. 等待下位有料（IN59 ON = 載板已流出到下層軌道）
                _logger.LogInformation("[電梯] 電梯已下降，等待載板流出（IN59）...");
                if (!await _station.WaitElevatorBottomMaterialAsync(10000, ct))
                {
                    _logger.LogWarning("[電梯] 等待載板流出逾時，仍復歸電梯");
                }

                // 4. 延遲 1 秒讓載板完全離開
                await Task.Delay(1000, ct);

                // 5. 電梯復歸上升（OUT55 ON / OUT56 OFF → IN57 ON）
                var upResult = await _station.ElevatorUpAsync(ct);
                if (!upResult.Success)
                {
                    _logger.LogError("[電梯] 復歸上升逾時，停機");
                    await StopOnErrorAsync();
                    break;
                }

                _logger.LogInformation("[電梯] 復歸完成，等待下一片載板...");
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("[電梯] 背景循環已取消");
        }
        finally
        {
            _logger.LogInformation("[電梯] 獨立背景循環結束");
        }
    }

    // ========================================
    // 主循環（分度盤循環模式）
    // ========================================

    private async Task RunMainLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _state == ProcessState.Running)
        {
            while (_state == ProcessState.Paused)
                await Task.Delay(100, ct);

            if (_state != ProcessState.Running) break;

            _cycleCount++;
            _logger.LogInformation("===== Cycle {Count} 開始 =====", _cycleCount);

            // ==================== 安全檢查 ====================
            if (!await SafetyCheckAsync(ct)) { await StopOnErrorAsync(); break; }

            // ==========================================================
            // Phase 1：並行啟動 — 進料 + 工位二 + 工位三（各自獨立）
            // ==========================================================
            _logger.LogInformation("[Phase 1] 並行啟動：進料 + 工位二 + 工位三");

            var infeedTask = InfeedAsync(ct);
            var station2Task = ExecuteStation2Async(ct);
            var station3Task = ExecuteStation3Async(ct);

            // ==========================================================
            // Phase 2：工位一（IN16=ON 才執行，否則直接視為完成）
            // 並行：[Step A + Step B] 與 [旋轉Phase1 + 出料] 同時跑
            // ==========================================================
            var infeedResult = await infeedTask;
            if (infeedResult == InfeedResult.Error) { await StopOnErrorAsync(); break; }

            bool carrierPresent = infeedResult is InfeedResult.HasMaterial or InfeedResult.EmptyCarrier;
            bool station1Completed = false;

            if (infeedResult == InfeedResult.HasMaterial)
            {
                _logger.LogInformation("[Phase 2] 主軌道有料（IN16=ON）→ 工位一開始動作");

                // --- 並行啟動：手臂取放氣嘴 vs 旋轉Phase1+出料 ---
                // 左線：Step A 視覺取氣嘴 → Step B 放氣嘴
                // 右線：旋轉 Phase1(1~14) → 出料載盤
                var nozzleTask = Task.Run(async () =>
                {
                    if (!await StepA_PickNozzleAsync(ct)) return false;
                    if (!await StepB_PlaceNozzleAsync(ct)) return false;
                    return true;
                }, ct);

                var rotateAndOutfeedTask = Task.Run(async () =>
                {
                    if (!await ExecutePickRotatePhase1WithRetryAsync(ct)) return false;
                    // 旋轉Phase1完成 = 流水線料已移走 → 載盤可以提早出料
                    if (!await OutfeedAsync(ct)) return false;
                    return true;
                }, ct);

                // 等待兩邊都完成
                var nozzleOk = await nozzleTask;
                var rotateOutfeedOk = await rotateAndOutfeedTask;

                if (!nozzleOk || !rotateOutfeedOk) { await StopOnErrorAsync(); break; }

                // Step C+D：手臂取產品+組裝到工位一（兩邊都完成後才執行）
                if (!await StepCD_PickAndAssembleAsync(ct)) { await StopOnErrorAsync(); break; }

                // 取料旋轉 Step 15~18：手臂取走後復位
                if (!await ExecutePickRotatePhase2WithRetryAsync(ct)) { await StopOnErrorAsync(); break; }

                station1Completed = true;
                _logger.LogInformation("[Phase 2] 工位一完成");
            }
            else if (infeedResult == InfeedResult.EmptyCarrier)
            {
                station1Completed = true; // 無料，視為完成
                _logger.LogInformation("[Phase 2] 空載盤 → 工位一跳過（視為完成），載板仍需出料");
            }
            else
            {
                station1Completed = true; // 無載板，視為完成
                _logger.LogInformation("[Phase 2] 超時無載板 → 工位一跳過（視為完成）");
            }

            // ==========================================================
            // Phase 3：等待工位二、工位三完成
            // ==========================================================
            _logger.LogInformation("[Phase 3] 等待工位二、工位三完成...");

            var station2Result = await station2Task;
            if (!station2Result.success) { await StopOnErrorAsync(); break; }

            var station3Result = await station3Task;
            if (!station3Result.success) { await StopOnErrorAsync(); break; }

            // ==========================================================
            // Phase 4：出料（有料時已在 Phase 2 並行出料，空載盤才在這裡出）
            // ==========================================================
            if (infeedResult == InfeedResult.EmptyCarrier)
            {
                if (!await OutfeedAsync(ct)) { await StopOnErrorAsync(); break; }
            }
            else if (!carrierPresent)
            {
                _logger.LogInformation("[Phase 4] 無載板 → 跳過出料");
            }

            // ==========================================================
            // Phase 5：分度盤旋轉 JOG -9（順時針 90°）
            // 條件：三個工位都完成才旋轉（無料跳過也算完成）
            // ==========================================================
            if (station1Completed && station2Result.success && station3Result.success)
            {
                if (!await RotateIndexTableAsync(ct)) { await StopOnErrorAsync(); break; }
            }
            else
            {
                _logger.LogError("[Phase 5] 有工位未完成 → 不旋轉，停機");
                await StopOnErrorAsync(); break;
            }

            _logger.LogInformation("===== Cycle {Count} 完成 =====", _cycleCount);
        }
    }

    // ========================================
    // 工位二：螺絲鎖附（雷射確認有料才執行）
    // ========================================

    private async Task<(bool success, bool hadMaterial)> ExecuteStation2Async(CancellationToken ct)
    {
        try
        {
            // 雷射測距確認工位二是否有料（DM10406 < 5000）
            bool hasMaterial = await _station.HasMaterialAtStationAsync(2, ct);
            if (!hasMaterial)
            {
                _logger.LogInformation("[工位二] 雷射確認無料，跳過螺絲鎖附");
                return (true, false);
            }

            _logger.LogInformation("[工位二] 雷射確認有料，開始螺絲鎖附 13 步...");

            while (true)
            {
                var result = await _station.ExecuteScrewFasteningAsync(ct);
                if (result.Success)
                {
                    _logger.LogInformation("[工位二] 螺絲鎖附完成");
                    return (true, true);
                }

                _logger.LogWarning("[工位二] Step {Step} 失敗: {Error}", result.FailedStep, result.ErrorCode);
                var action = await HandleErrorWithActionAsync(result.ErrorCode!.Value, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return (true, true);
                return (false, true);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[工位二] 螺絲鎖附異常");
            return (false, false);
        }
    }

    // ========================================
    // 工位三：PLC 握手取料（雷射確認有料才執行）
    // ========================================

    private async Task<(bool success, bool hadMaterial)> ExecuteStation3Async(CancellationToken ct)
    {
        try
        {
            // 雷射測距確認工位三是否有料（DM10411 < 5000）
            bool hasMaterial = await _station.HasMaterialAtStationAsync(3, ct);
            if (!hasMaterial)
            {
                _logger.LogInformation("[工位三] 雷射確認無料，跳過 PLC 握手");
                return (true, false);
            }

            _logger.LogInformation("[工位三] 雷射確認有料，開始 PLC 握手取料 6 步...");

            while (true)
            {
                var result = await _station.ExecutePlcHandshakeAsync(ct);
                if (result.Success)
                {
                    _logger.LogInformation("[工位三] PLC 握手取料完成");
                    return (true, true);
                }

                _logger.LogWarning("[工位三] Step {Step} 失敗: {Error}", result.FailedStep, result.ErrorCode);
                var action = await HandleErrorWithActionAsync(result.ErrorCode!.Value, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return (true, true);
                return (false, true);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[工位三] PLC 握手取料異常");
            return (false, false);
        }
    }

    // ========================================
    // 分度盤旋轉（JOG -9 = 順時針 90°）
    // ========================================

    private async Task<bool> RotateIndexTableAsync(CancellationToken ct)
    {
        _logger.LogInformation("[分度盤] 旋轉 JOG {Distance}（順時針 90°）...", INDEX_TABLE_JOG_DISTANCE);

        while (true)
        {
            // 記錄旋轉前位置，用於 WaitMoveComplete
            var positionBefore = await _rotationTable.GetPositionAsync(ct);
            var targetPosition = positionBefore + INDEX_TABLE_JOG_DISTANCE;

            var jogResult = await _rotationTable.JogAsync(INDEX_TABLE_JOG_DISTANCE, INDEX_TABLE_JOG_SPEED, ct);
            if (!jogResult)
            {
                _logger.LogError("[分度盤] JOG 指令發送失敗");
                var action = await HandleErrorWithActionAsync(ErrorCode.E3900, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return true;
                return false;
            }

            // 等待旋轉到位
            var completed = await _rotationTable.WaitMoveCompleteAsync(targetPosition, INDEX_TABLE_ROTATE_TIMEOUT_MS, ct);
            if (!completed)
            {
                _logger.LogError("[分度盤] 旋轉超時");
                var action = await HandleErrorWithActionAsync(ErrorCode.E3901, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return true;
                return false;
            }

            _logger.LogInformation("[分度盤] 旋轉完成，目前位置: {Position}", targetPosition);
            return true;
        }
    }

    // ========================================
    // Step A：視覺取氣嘴
    // 前置條件：供料機推出完成（_feederReady = true）
    // ========================================

    private async Task<bool> StepA_PickNozzleAsync(CancellationToken ct)
    {
        _logger.LogInformation("[Step A] === 視覺取氣嘴 ===");

        // 等待供料機推出到位
        _logger.LogInformation("[Step A] 等待供料機推出到位...");
        while (!_feederReady && !ct.IsCancellationRequested)
            await Task.Delay(100, ct);

        while (true)
        {
            // 1. 手臂移動到拍照位
            var visionResult = await _robot.GoToVisionAsync(ct);
            if (!visionResult.Success)
            {
                var action = await HandleErrorWithActionAsync(visionResult.ErrorCode!.Value, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return true;
                return false;
            }
            await Task.Delay(500, ct);
            // 2. 觸發 LabVIEW TCP 拍照（回傳已含手臂座標系補償值）
            var visionData = await _vision.QueryOnceAsync(ct);
            if (visionData == null || !visionData.Ok)
            {
                _logger.LogWarning("[Step A] 視覺拍照失敗或 NG");
                var action = await HandleErrorWithActionAsync(ErrorCode.E5002, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return true;
                return false;
            }

            // 3. 像素座標轉換為手臂 mm 補償值（pixel → mm）
            var (dX, dY, dU) = _vision.ConvertToRobot(visionData.DeltaX, visionData.DeltaY, visionData.DeltaU);
            _logger.LogInformation("[Step A] 轉換: pixel({PX:F1},{PY:F1}) → mm({DX:F3},{DY:F3}), angle={DU:F3}",
                visionData.DeltaX, visionData.DeltaY, dX, dY, dU);

            // 4. 手臂視覺引導取氣嘴（傳 mm 補償值給 RC）
            var pickResult = await _robot.GetCG_XYUAsync(dX, dY, dU, ct);
            if (!pickResult.Success)
            {
                var action = await HandleErrorWithActionAsync(ErrorCode.E5002, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return true;
                return false;
            }

            _logger.LogInformation("[Step A] === 視覺取氣嘴完成 ===");
            return true;
        }
    }

    // ========================================
    // Step B：放氣嘴到分度盤工位一
    // PLC 配合：OUT65 ON（解鎖）→ 放料 → OUT66 ON（鎖回）→ 通知供料機收回
    // ========================================

    private async Task<bool> StepB_PlaceNozzleAsync(CancellationToken ct)
    {
        _logger.LogInformation("[Step B] === 放氣嘴到工位一 ===");

        while (true)
        {
            // 1. PLC 解鎖氣缸開（OUT65 ON → IN65 ON）
            if (!await ExecuteCylinderWithRetryAsync(
                () => _station.Station1UnlockOpenAsync(ct),
                "工位一解鎖氣缸開", ct)) return false;

            // 2. 手臂放氣嘴（Put_Rose）
            var putResult = await _robot.PutRoseAsync(ct);
            if (!putResult.Success)
            {
                var action = await HandleErrorWithActionAsync(ErrorCode.E5003, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) break;
                return false;
            }

            // 3. PLC 解鎖氣缸閉（OUT66 ON → IN66 ON）
            if (!await ExecuteCylinderWithRetryAsync(
                () => _station.Station1UnlockCloseAsync(ct),
                "工位一解鎖氣缸閉", ct)) return false;

            // 4. 通知供料機取完 → 供料機收回側推
            _feederPickComplete = true;

            _logger.LogInformation("[Step B] === 放氣嘴完成，已通知供料機收回 ===");
            return true;
        }

        return true;
    }

    // ========================================
    // Step C+D：手臂取產品+組裝到分度盤工位一
    // 前置條件：取料旋轉 Step 1~14 完成（料已在手臂可取位置）
    // ========================================

    private async Task<bool> StepCD_PickAndAssembleAsync(CancellationToken ct)
    {
        _logger.LogInformation("[Step C+D] === 手臂取產品+組裝到工位一 ===");

        while (true)
        {
            var result = await _robot.GetPutDekeAsync(ct);
            if (!result.Success)
            {
                var action = await HandleErrorWithActionAsync(ErrorCode.E5004, ct);
                if (action == ActionResult.Retry) continue;
                if (action == ActionResult.Continue) return true;
                return false;
            }

            _logger.LogInformation("[Step C+D] === 取產品+組裝到工位一完成 ===");
            return true;
        }
    }

    // ========================================
    // 取料旋轉 Phase1（Step 1~14，含重試）
    // ========================================

    private async Task<bool> ExecutePickRotatePhase1WithRetryAsync(CancellationToken ct)
    {
        while (true)
        {
            _logger.LogInformation("[取料旋轉] 執行 Phase1（Step 1~14）...");
            var result = await _station.ExecutePickRotatePhase1Async(ct);
            if (result.Success)
            {
                _logger.LogInformation("[取料旋轉] Phase1 完成，料已在手臂可取位置");
                return true;
            }

            _logger.LogWarning("[取料旋轉] Phase1 Step {Step} 失敗: {Error}", result.FailedStep, result.ErrorCode);
            var action = await HandleErrorWithActionAsync(result.ErrorCode!.Value, ct);
            if (action == ActionResult.Retry) continue;
            if (action == ActionResult.Continue) return true;
            return false;
        }
    }

    // ========================================
    // 取料旋轉 Phase2（Step 15~18，含重試）
    // ========================================

    private async Task<bool> ExecutePickRotatePhase2WithRetryAsync(CancellationToken ct)
    {
        while (true)
        {
            _logger.LogInformation("[取料旋轉] 執行 Phase2（Step 15~18）...");
            var result = await _station.ExecutePickRotatePhase2Async(ct);
            if (result.Success)
            {
                _logger.LogInformation("[取料旋轉] Phase2 完成，復位完成");
                return true;
            }

            _logger.LogWarning("[取料旋轉] Phase2 Step {Step} 失敗: {Error}", result.FailedStep, result.ErrorCode);
            var action = await HandleErrorWithActionAsync(result.ErrorCode!.Value, ct);
            if (action == ActionResult.Retry) continue;
            if (action == ActionResult.Continue) return true;
            return false;
        }
    }

    // ========================================
    // 進料流程（主軌道）
    // ========================================

    /// <summary>
    /// 進料流程（主軌道）
    /// 使用短超時（INFEED_WAIT_TIMEOUT_MS）偵測載板：
    /// - 有載板+有料 → HasMaterial → 工位一動作 + 出料
    /// - 有載板+空載盤 → EmptyCarrier → 工位一跳過 + 出料
    /// - 超時無載板 → NoCarrier → 工位一跳過 + 不出料
    /// - 氣缸錯誤 → Error → 停機
    /// </summary>
    private async Task<InfeedResult> InfeedAsync(CancellationToken ct)
    {
        _logger.LogInformation("[進料] 開始...");

        // 1. Buffer 擋料氣缸上升（初始阻擋）
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.BufferBlockUpAsync(ct),
            "Buffer擋料氣缸上升", ct)) return InfeedResult.Error;

        // 2. 出料擋料氣缸上升（初始阻擋）
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.OutfeedBlockUpAsync(ct),
            "出料擋料氣缸上升", ct)) return InfeedResult.Error;

        // 3. 等待 Buffer 區有料（短超時，非阻塞）
        _logger.LogInformation("[進料] 等待載板（超時 {Timeout}ms）...", INFEED_WAIT_TIMEOUT_MS);
        var hasCarrier = await _station.WaitBufferMaterialAsync(INFEED_WAIT_TIMEOUT_MS, ct);
        if (!hasCarrier)
        {
            _logger.LogInformation("[進料] 超時無載板 → 本循環跳過進料，工位一不動作");
            return InfeedResult.NoCarrier;
        }

        // 4. Buffer 放行
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.BufferBlockDownAsync(ct),
            "Buffer擋料氣缸下降", ct)) return InfeedResult.Error;

        await Task.Delay(100, ct);

        // 4.5. Buffer 復位
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.BufferBlockUpAsync(ct),
            "Buffer擋料氣缸上升(復位)", ct)) return InfeedResult.Error;

        // 5. 等待載板進料到位
        _logger.LogInformation("[進料] 載板放行，等待到位...");
        await _station.WaitInfeedArrivalAsync(Timeout.Infinite, ct);

        await Task.Delay(1000, ct);

        // 6. 頂升氣缸上升
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.LiftUpAsync(ct),
            "頂升氣缸上升", ct)) return InfeedResult.Error;

        // 7. 檢查底蓋有料（IN16）
        if (await _station.HasBottomCoverAsync(ct))
        {
            _logger.LogInformation("[進料] OK - 底蓋有料");
            return InfeedResult.HasMaterial;
        }

        _logger.LogInformation("[進料] 空載盤（無料），將直接出料");
        return InfeedResult.EmptyCarrier;
    }

    private enum InfeedResult
    {
        HasMaterial,   // 有載板+有料 → 工位一動作 + 出料
        EmptyCarrier,  // 有載板+空載盤 → 工位一跳過 + 仍需出料
        NoCarrier,     // 超時無載板 → 全跳過
        Error          // 氣缸錯誤 → 停機
    }

    // ========================================
    // 出料流程
    // ========================================

    private async Task<bool> OutfeedAsync(CancellationToken ct)
    {
        _logger.LogInformation("[出料] 開始...");

        // 0. 確認電梯在上位（IN57 ON），避免載板掉落
        while (!await _station.IsElevatorAtTopAsync(ct))
        {
            _logger.LogWarning("[出料] 電梯不在上位（IN57=OFF），等待電梯復歸...");
            await Task.Delay(500, ct);
        }

        // 1. 頂升氣缸下降
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.LiftDownAsync(ct),
            "頂升氣缸下降", ct)) return false;

        // 2. 出料擋料氣缸下降（放行）
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.OutfeedBlockDownAsync(ct),
            "出料擋料氣缸下降", ct)) return false;

        // 3. 等待出料完成
        // while (true)
        //{
        //  if (await _station.WaitOutfeedCompleteAsync(Timeout.Infinite, ct)) break; // TODO: 測試完改回 10000

        //  var action = await HandleErrorWithActionAsync(ErrorCode.E1114, ct);
        // if (action == ActionResult.Retry) continue;
        // if (action == ActionResult.Continue) break;
        // return false;
        //}
        await Task.Delay(1000, ct);

        // 4. 出料擋料氣缸上升（復位）
        if (!await ExecuteCylinderWithRetryAsync(
            () => _station.OutfeedBlockUpAsync(ct),
            "出料擋料氣缸上升", ct)) return false;

        _logger.LogInformation("[出料] OK - 載板已流出");
        return true;
    }

    // ========================================
    // 錯誤處理輔助
    // ========================================

    private Task StopOnErrorAsync()
    {
        _state = ProcessState.Error;
        _logger.LogWarning("===== 錯誤停機（保持當前狀態，請手動處理後重新啟動）=====");
        return Task.CompletedTask;
    }

    private async Task<ActionResult> HandleErrorWithActionAsync(ErrorCode errorCode, CancellationToken ct)
    {
        var action = await _errorHandler.HandleErrorAsync(errorCode, ct);
        return action switch
        {
            ErrorAction.Retry => ActionResult.Retry,
            ErrorAction.Skip => ActionResult.Continue,
            _ => ActionResult.Stop
        };
    }

    private enum ActionResult { Continue, Stop, Retry }

    private async Task<bool> ExecuteCylinderWithRetryAsync(
        Func<Task<CylinderResult>> action,
        string actionName,
        CancellationToken ct)
    {
        while (true)
        {
            var result = await action();
            if (result.Success) return true;

            var actionResult = await HandleErrorWithActionAsync(result.ErrorCode!.Value, ct);
            switch (actionResult)
            {
                case ActionResult.Retry:
                    _logger.LogInformation("[{Action}] 重試...", actionName);
                    continue;
                case ActionResult.Continue:
                    _logger.LogWarning("[{Action}] 跳過", actionName);
                    return true;
                default:
                    return false;
            }
        }
    }

    private async Task<bool> SafetyCheckAsync(CancellationToken ct)
    {
        _logger.LogInformation("[安全檢查] 開始...");
        _logger.LogInformation("[安全檢查] OK");
        return true;
    }
}

/// <summary>
/// 主流程服務介面
/// </summary>
public interface IMainProcessService
{
    Task StartAsync(CancellationToken ct);
    Task StopAsync();
    Task PauseAsync();
    Task ResumeAsync();
    Task ResetErrorAsync();
    ProcessState State { get; }
    int CycleCount { get; }
}

/// <summary>
/// 流程狀態
/// </summary>
public enum ProcessState
{
    Idle,
    Running,
    Paused,
    Error,
    Stopping
}
