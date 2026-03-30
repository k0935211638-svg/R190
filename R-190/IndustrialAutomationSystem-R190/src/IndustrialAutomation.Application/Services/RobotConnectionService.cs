using System;
using System.ComponentModel;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.Services;

public class RobotConnectionService : INotifyPropertyChanged
{
    private readonly IEpsonRobotController _robotController;
    private readonly IRobotActionClient? _actionClient;
    private readonly ILogger<RobotConnectionService> _logger;

    // 最後的錯誤訊息
    public string LastErrorMessage { get; private set; } = string.Empty;

    // 標誌：是否正在執行自動流程（用於暫停位置監控）
    public bool IsExecutingAutoProcess { get; private set; } = false;

    // Robot IO 錯誤事件（舊版，保留相容性）
    public event Action<string>? OnRobotError;

    // Robot IO 錯誤事件（新版，包含 IO 狀態）
    public event EventHandler<RobotIoErrorEventArgs>? RobotIoError;

    public RobotConnectionService(
        IEpsonRobotController robotController,
        ILogger<RobotConnectionService> logger,
        IRobotActionClient? actionClient = null)
    {
        _robotController = robotController;
        _logger = logger;
        _actionClient = actionClient;
    }

    public bool IsConnected => _robotController.IsConnected;
    public bool IsForegroundConnected => _actionClient?.IsConnected == true;
    public string ConnectionStatus => IsConnected ? (IsForegroundConnected ? "已連接 (雙通道)" : "已連接 (Background)") : "未連接";
    public string ConnectionColor => IsConnected ? "#4CAF50" : "#F44336";
    public string IpAddress => "192.168.0.100";
    public int Port => 57010;
    public string DisplayText => $"{IpAddress}:{Port}";

    public event PropertyChangedEventHandler? PropertyChanged;

    public async Task<bool> ConnectAsync()
    {
        try
        {
            _logger.LogInformation("開始連接RC70 Background (Port 57010)...");
            var result = await _robotController.ConnectAsync();

            if (!result.IsSuccess)
            {
                _logger.LogError($"RC70 Background 連接失敗: {result.Message}");
                NotifyConnectionStatusChanged();
                return false;
            }

            _logger.LogInformation("RC70 Background 連接成功 (Port 57010)");

            NotifyConnectionStatusChanged();
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接設備時發生異常");
            NotifyConnectionStatusChanged();
            return false;
        }
    }

    /// <summary>
    /// 連接 Foreground TCP Server (Port 57020)
    /// </summary>
    public async Task<bool> ConnectForegroundAsync()
    {
        if (_actionClient == null)
        {
            _logger.LogWarning("IRobotActionClient 未注入，跳過 Foreground 連線");
            return false;
        }

        try
        {
            _logger.LogInformation("開始連接 Foreground TCP Server (Port 57020)...");
            var success = await _actionClient.ConnectAsync();

            if (success)
            {
                _logger.LogInformation("Foreground TCP Server 連接成功 (Port 57020)");
            }
            else
            {
                _logger.LogWarning("Foreground TCP Server 連接失敗 (Port 57020)");
            }

            NotifyConnectionStatusChanged();
            return success;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接 Foreground TCP Server 時發生異常");
            NotifyConnectionStatusChanged();
            return false;
        }
    }

    // ===== 前景程式控制（透過 Background.prg #203）=====

    /// <summary>
    /// 啟動前景程式 (StartMain main)，使 #202 Server 開啟
    /// </summary>
    public async Task<bool> StartMainProgramAsync()
    {
        if (!IsConnected)
        {
            _logger.LogWarning("Background TCP 未連接，無法啟動前景程式");
            return false;
        }

        try
        {
            _logger.LogInformation("啟動前景程式 (StartMain main)...");
            var result = await _robotController.StartMainProgramAsync();

            if (result.IsSuccess)
            {
                _logger.LogInformation("前景程式已啟動，#202 Server 已開啟");
                return true;
            }

            _logger.LogWarning("啟動前景程式失敗: {Message}", result.Message);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "啟動前景程式時發生異常");
            return false;
        }
    }

    /// <summary>
    /// 暫停前景程式 (Halt main)
    /// </summary>
    public async Task<bool> PauseMainProgramAsync()
    {
        if (!IsConnected)
        {
            _logger.LogWarning("Background TCP 未連接，無法暫停前景程式");
            return false;
        }

        try
        {
            _logger.LogInformation("暫停前景程式 (Halt main)...");
            var result = await _robotController.PauseMainProgramAsync();

            if (result.IsSuccess)
            {
                _logger.LogInformation("前景程式已暫停");
                return true;
            }

            _logger.LogWarning("暫停前景程式失敗: {Message}", result.Message);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "暫停前景程式時發生異常");
            return false;
        }
    }

    /// <summary>
    /// 恢復前景程式 (Resume main)
    /// </summary>
    public async Task<bool> ResumeMainProgramAsync()
    {
        if (!IsConnected)
        {
            _logger.LogWarning("Background TCP 未連接，無法恢復前景程式");
            return false;
        }

        try
        {
            _logger.LogInformation("恢復前景程式 (Resume main)...");
            var result = await _robotController.ResumeMainProgramAsync();

            if (result.IsSuccess)
            {
                _logger.LogInformation("前景程式已恢復");
                return true;
            }

            _logger.LogWarning("恢復前景程式失敗: {Message}", result.Message);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "恢復前景程式時發生異常");
            return false;
        }
    }

    /// <summary>
    /// 關閉前景程式的 Port (CloseNet #202)
    /// </summary>
    public async Task<bool> CloseMainPortAsync()
    {
        if (!IsConnected)
        {
            _logger.LogWarning("Background TCP 未連接，無法關閉前景程式 Port");
            return false;
        }

        try
        {
            _logger.LogInformation("關閉前景程式 Port (#202)...");
            var result = await _robotController.CloseMainPortAsync();

            if (result.IsSuccess)
            {
                _logger.LogInformation("前景程式 Port 已關閉");
                return true;
            }

            _logger.LogWarning("關閉前景程式 Port 失敗: {Message}", result.Message);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "關閉前景程式 Port 時發生異常");
            return false;
        }
    }

    /// <summary>
    /// 透過 Foreground TCP (Port 57020) 執行動作指令
    /// </summary>
    public async Task<(bool Success, string Response)> ExecuteActionAsync(string command, params string[] parameters)
    {
        if (_actionClient == null || !_actionClient.IsConnected)
        {
            _logger.LogWarning("Foreground TCP 未連接，無法執行動作: {Command}", command);
            return (false, "Foreground TCP 未連接");
        }

        try
        {
            IsExecutingAutoProcess = true;
            return await _actionClient.SendActionAsync(command, parameters);
        }
        finally
        {
            IsExecutingAutoProcess = false;
        }
    }

    /// <summary>
    /// 取得 IRobotActionClient 實例（供 ViewModel 等直接使用）
    /// </summary>
    public IRobotActionClient? ActionClient => _actionClient;

    public async Task<bool> DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("開始斷開RC70機器人...");
            var result = await _robotController.DisconnectAsync();

            // 同時斷開 Foreground TCP
            if (_actionClient != null)
            {
                await _actionClient.DisconnectAsync();
                _logger.LogInformation("Foreground TCP Server 已斷開");
            }

            _logger.LogInformation("RC70機器人已斷開");
            NotifyConnectionStatusChanged();
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開設備時發生異常");
            NotifyConnectionStatusChanged();
            return false;
        }
    }

    public void NotifyConnectionStatusChanged()
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsConnected)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConnectionStatus)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ConnectionColor)));
    }

    // 機器人控制方法
    public async Task<bool> MoveToPositionAsync(double x, double y, double z)
    {
        if (!IsConnected) return false;

        try
        {
            _logger.LogInformation($"移動到位置: X={x}, Y={y}, Z={z}");
            var result = await _robotController.MoveToPositionAsync(new Domain.Entities.Position { X = x, Y = y, Z = z });
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動到位置時發生異常");
            return false;
        }
    }

    public async Task<bool> HomeAsync()
    {
        if (!IsConnected) return false;

        try
        {
            _logger.LogInformation("開始歸零操作");
            var result = await _robotController.HomeAsync();
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "歸零操作時發生異常");
            return false;
        }
    }

    public async Task<bool> MotorOnAsync()
    {
        if (!IsConnected) return false;

        try
        {
            IsExecutingAutoProcess = true;
            _logger.LogInformation("開啟馬達");
            var result = await _robotController.MotorOnAsync();
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "開啟馬達時發生異常");
            return false;
        }
        finally
        {
            IsExecutingAutoProcess = false;
        }
    }

    public async Task<bool> MotorOffAsync()
    {
        if (!IsConnected) return false;

        try
        {
            IsExecutingAutoProcess = true;
            _logger.LogInformation("關閉馬達");
            var result = await _robotController.MotorOffAsync();
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "關閉馬達時發生異常");
            return false;
        }
        finally
        {
            IsExecutingAutoProcess = false;
        }
    }

    public async Task<Domain.Entities.Position?> GetCurrentPositionAsync()
    {
        if (!IsConnected) return null;

        try
        {
            var result = await _robotController.GetCurrentPositionAsync();
            return result.IsSuccess ? result.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "獲取當前位置時發生異常");
            return null;
        }
    }

    /// <summary>
    /// 取得當前左右手位置
    /// </summary>
    /// <returns>EPSON 定義: 1=Righty(R), 2=Lefty(L), 0=失敗</returns>
    public async Task<int> GetHandAsync()
    {
        if (_actionClient == null || !_actionClient.IsConnected)
        {
            return 0;
        }

        try
        {
            return await _actionClient.GetHandAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "獲取 Hand 狀態時發生異常");
            return 0;
        }
    }

    // ===== 點位同步方法 =====

    /// <summary>
    /// 從 RC70 讀取所有點位
    /// </summary>
    public async Task<List<Domain.Entities.Position>> GetAllPointsFromRc70Async(int startPoint = 0, int count = 100)
    {
        if (!IsConnected) return new List<Domain.Entities.Position>();

        try
        {
            _logger.LogInformation("從 RC70 讀取點位 P{Start} ~ P{End}...", startPoint, startPoint + count - 1);
            var result = await _robotController.GetAllPointsAsync(startPoint, count);

            if (result.IsSuccess && result.Data != null)
            {
                _logger.LogInformation("成功讀取 {Count} 個點位", result.Data.Count);
                return result.Data;
            }

            _logger.LogWarning("讀取點位失敗: {Message}", result.Message);
            return new List<Domain.Entities.Position>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "從 RC70 讀取點位時發生異常");
            return new List<Domain.Entities.Position>();
        }
    }

    /// <summary>
    /// 讀取單一點位
    /// </summary>
    public async Task<Domain.Entities.Position?> GetPointFromRc70Async(int pointNumber)
    {
        if (!IsConnected) return null;

        try
        {
            var result = await _robotController.GetPointAsync(pointNumber);
            return result.IsSuccess ? result.Data : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取點位 P{PointNumber} 時發生異常", pointNumber);
            return null;
        }
    }

    /// <summary>
    /// 將點位寫入 RC70
    /// </summary>
    public async Task<bool> SetPointToRc70Async(Domain.Entities.Position position)
    {
        if (!IsConnected) return false;

        try
        {
            _logger.LogInformation("寫入點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}, U={U:F3}",
                position.PointNumber, position.X, position.Y, position.Z, position.U);

            var result = await _robotController.SetPointAsync(position);

            if (result.IsSuccess)
            {
                _logger.LogInformation("點位 P{PointNumber} 寫入成功", position.PointNumber);
            }
            else
            {
                _logger.LogWarning("點位 P{PointNumber} 寫入失敗: {Message}", position.PointNumber, result.Message);
            }

            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "寫入點位 P{PointNumber} 時發生異常", position.PointNumber);
            return false;
        }
    }

    /// <summary>
    /// 教導點位（將當前位置存入指定點位）
    /// </summary>
    public async Task<Domain.Entities.Position?> TeachPointToRc70Async(int pointNumber)
    {
        if (!IsConnected) return null;

        try
        {
            _logger.LogInformation("教導點位 P{PointNumber} (存入當前位置)...", pointNumber);

            var result = await _robotController.TeachPointAsync(pointNumber);

            if (result.IsSuccess)
            {
                _logger.LogInformation("點位 P{PointNumber} 教導成功", pointNumber);

                // 讀取剛存入的點位座標
                var pointResult = await _robotController.GetPointAsync(pointNumber);
                return pointResult.IsSuccess ? pointResult.Data : null;
            }

            _logger.LogWarning("點位 P{PointNumber} 教導失敗: {Message}", pointNumber, result.Message);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "教導點位 P{PointNumber} 時發生異常", pointNumber);
            return null;
        }
    }

    /// <summary>
    /// 移動到指定點位
    /// </summary>
    public async Task<bool> MoveToPointAsync(int pointNumber)
    {
        if (!IsConnected) return false;

        try
        {
            // 暫停位置輪詢，避免移動期間命令衝突導致斷線
            IsExecutingAutoProcess = true;
            _logger.LogInformation("移動到點位 P{PointNumber}...", pointNumber);
            var result = await _robotController.MoveToPointAsync(pointNumber);

            if (result.IsSuccess)
            {
                _logger.LogInformation("已移動到點位 P{PointNumber}", pointNumber);
            }
            else
            {
                _logger.LogWarning("移動到點位 P{PointNumber} 失敗: {Message}", pointNumber, result.Message);
            }

            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動到點位 P{PointNumber} 時發生異常", pointNumber);
            return false;
        }
        finally
        {
            IsExecutingAutoProcess = false;
        }
    }

    /// <summary>
    /// 門型移動到指定點位 (JUMP)
    /// </summary>
    public async Task<bool> JumpToPointAsync(int pointNumber)
    {
        if (!IsConnected) return false;

        try
        {
            // 暫停位置輪詢，避免移動期間命令衝突導致斷線
            IsExecutingAutoProcess = true;
            _logger.LogInformation("JUMP 到點位 P{PointNumber}...", pointNumber);
            var result = await _robotController.JumpToPointAsync(pointNumber);

            if (result.IsSuccess)
            {
                _logger.LogInformation("已 JUMP 到點位 P{PointNumber}", pointNumber);
            }
            else
            {
                _logger.LogWarning("JUMP 到點位 P{PointNumber} 失敗: {Message}", pointNumber, result.Message);
            }

            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "JUMP 到點位 P{PointNumber} 時發生異常", pointNumber);
            return false;
        }
        finally
        {
            IsExecutingAutoProcess = false;
        }
    }

    public async Task<bool> JogJointAsync(int joint, double distance)
    {
        if (!IsConnected) return false;

        try
        {
            _logger.LogInformation($"關節點動: 關節{joint} 移動距離{distance}");
            
            // 將關節號轉換為軸名稱
            string axisName = joint switch
            {
                1 => "J1",
                2 => "J2",
                3 => "J3",
                4 => "J4",
                5 => "J5",
                6 => "J6",
                _ => throw new ArgumentException($"不支援的關節號: {joint}")
            };
            
            var result = await _robotController.JogAsync(axisName, distance);
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "關節點動時發生異常");
            return false;
        }
    }

    public async Task<bool> JogAxisAsync(string axis, double distance)
    {
        if (!IsConnected) return false;

        try
        {
            IsExecutingAutoProcess = true;
            _logger.LogInformation($"軸點動: {axis}軸 移動距離{distance}");
            var result = await _robotController.JogAsync(axis, distance);
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "軸點動時發生異常");
            return false;
        }
        finally
        {
            IsExecutingAutoProcess = false;
        }
    }

    public async Task<bool> ExecuteAutoScrewAsync()
    {
        if (!IsConnected) return false;

        try
        {
            _logger.LogInformation("開始執行自動鎖螺絲流程");
            var result = await _robotController.ExecuteFunctionAsync("getscrew");

            if (result.IsSuccess)
            {
                _logger.LogInformation("自動鎖螺絲流程執行完成");
                return true;
            }
            else
            {
                _logger.LogWarning("自動鎖螺絲流程執行失敗: {Message}", result.Message);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "執行自動鎖螺絲流程時發生異常");
            return false;
        }
    }

    public async Task<bool> ExecuteProbetestAsync()
    {
        if (!IsConnected) return false;

        try
        {
            _logger.LogInformation("開始執行Probetest逐點裝配測試流程");
            var result = await _robotController.ExecuteFunctionAsync("Probetest");

            if (result.IsSuccess)
            {
                _logger.LogInformation("Probetest流程執行完成");
                return true;
            }
            else
            {
                _logger.LogWarning("Probetest流程執行失敗: {Message}", result.Message);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "執行Probetest流程時發生異常");
            return false;
        }
    }

    public async Task<bool> SetOutputAsync(int outputNumber, bool value)
    {
        if (!IsConnected)
        {
            _logger.LogWarning("⚠️ 無法設置手臂輸出 OUT{OutputNumber}：RC70 未連接 (IP: 192.168.0.100:202)", outputNumber);
            return false;
        }

        try
        {
            _logger.LogInformation("📤 設置手臂輸出 OUT{OutputNumber} = {Value}", outputNumber, value);
            var result = await _robotController.SetOutputAsync(outputNumber, value);
            if (result.IsSuccess)
            {
                _logger.LogInformation("✅ 手臂輸出 OUT{OutputNumber} = {Value} 設置成功", outputNumber, value);
            }
            else
            {
                _logger.LogWarning("❌ 手臂輸出 OUT{OutputNumber} 設置失敗: {Message}", outputNumber, result.Message);
            }
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設置手臂輸出時發生異常");
            return false;
        }
    }

    public async Task<bool> GetInputAsync(int inputNumber)
    {
        if (!IsConnected) return false;

        try
        {
            var result = await _robotController.GetInputAsync(inputNumber);
            return result.IsSuccess && result.Data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取輸入時發生異常");
            return false;
        }
    }

    public async Task<bool> WaitForInputsAsync(int[] inputNumbers, bool expectedValue, int timeoutMs = 10000)
    {
        if (!IsConnected) return false;

        try
        {
            _logger.LogInformation("等待輸入訊號: IN{Inputs}", string.Join(", IN", inputNumbers));

            var startTime = DateTime.Now;
            while ((DateTime.Now - startTime).TotalMilliseconds < timeoutMs)
            {
                bool allInputsReady = true;
                foreach (var inputNumber in inputNumbers)
                {
                    var result = await _robotController.GetInputAsync(inputNumber);
                    if (!result.IsSuccess || result.Data != expectedValue)
                    {
                        allInputsReady = false;
                        break;
                    }
                }

                if (allInputsReady)
                {
                    _logger.LogInformation("所有輸入訊號已就緒");
                    return true;
                }

                await Task.Delay(100);
            }

            _logger.LogWarning("等待輸入訊號超時");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "等待輸入時發生異常");
            return false;
        }
    }

    /// <summary>
    /// 讀取手臂 IO 狀態 (R1 IN0-IN4, OUT0-OUT3)
    /// </summary>
    /// <returns>手臂 IO 狀態，若讀取失敗則返回 null</returns>
    public async Task<RobotIoStatusResult?> RequestRobotIoStatusAsync()
    {
        if (!IsConnected)
        {
            // 不要頻繁記錄，避免日誌過多（這個方法會被輪詢呼叫）
            return null;
        }

        // 正在執行命令時，跳過 IO 輪詢以避免 TCP 回應碰撞
        if (IsExecutingAutoProcess)
        {
            return null;
        }

        try
        {
            // 發送 requestio 命令到 RC70（使用主通道 port 202）
            // 注意：Main.prg 中 Case 是 "requestio"（不是 requestsio）
            var result = await _robotController.SendMessageAsync("requestio,,,,,,,,");
            if (!result.IsSuccess)
            {
                _logger.LogWarning("發送 requestsio 命令失敗: {Message}", result.Message);
                return null;
            }

            // 讀取回應
            var response = await _robotController.ReceiveMessageAsync(2000);
            if (!response.IsSuccess || string.IsNullOrEmpty(response.Data))
            {
                _logger.LogWarning("讀取 IO 狀態回應失敗");
                return null;
            }

            // 解析回應
            // 格式: requestsio_ok,In(0),In(1),inbita,Out(0),outbita#RealPos
            return ParseRobotIoStatus(response.Data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取手臂 IO 狀態時發生異常");
            return null;
        }
    }

    /// <summary>
    /// 解析 RC70 回傳的 IO 狀態
    /// </summary>
    /// <remarks>
    /// Main.prg 回傳格式: "requestio_ok 21, 0, 0, 15, 0# X:   91.306 Y:  418.043 ..."
    /// 注意：_ok 後面是空格，不是逗號
    /// </remarks>
    private RobotIoStatusResult? ParseRobotIoStatus(string response)
    {
        if (string.IsNullOrEmpty(response)) return null;

        try
        {
            // 移除前綴 (支援逗號或空格分隔)
            var data = response;

            // 嘗試多種前綴格式
            string[] prefixes = { "requestsio_ok,", "requestsio_ok ", "requestio_ok,", "requestio_ok " };
            bool foundPrefix = false;

            foreach (var prefix in prefixes)
            {
                if (data.StartsWith(prefix))
                {
                    data = data.Substring(prefix.Length);
                    foundPrefix = true;
                    break;
                }
            }

            if (!foundPrefix)
            {
                // 如果沒找到標準前綴，嘗試用正則表達式匹配
                var match = System.Text.RegularExpressions.Regex.Match(response, @"request(?:s)?io_ok[\s,]+(.+)");
                if (match.Success)
                {
                    data = match.Groups[1].Value;
                    foundPrefix = true;
                }
            }

            if (!foundPrefix)
            {
                _logger.LogWarning("IO 狀態回應格式不正確: {Response}", response);
                return null;
            }

            // 分離位置資訊 (用 # 分隔)
            var positionSplit = data.Split('#');
            var ioData = positionSplit[0].Trim();

            // 解析 IO 數值 (用逗號分隔)
            var parts = ioData.Split(',');
            if (parts.Length < 5)
            {
                _logger.LogWarning("IO 狀態資料不完整: {Data}, 需要至少 5 個值", ioData);
                return null;
            }

            var in0 = int.TryParse(parts[0].Trim(), out var i0) ? i0 : 0;
            var in1 = int.TryParse(parts[1].Trim(), out var i1) ? i1 : 0;
            var inBitA = int.TryParse(parts[2].Trim(), out var iba) ? iba : 0;
            var out0 = int.TryParse(parts[3].Trim(), out var o0) ? o0 : 0;
            var outBitA = int.TryParse(parts[4].Trim(), out var oba) ? oba : 0;

            _logger.LogDebug("解析 IO 狀態成功: In0={In0}, In1={In1}, Out0={Out0}", in0, in1, out0);

            return new RobotIoStatusResult
            {
                In0 = in0,
                In1 = in1,
                InBitA = inBitA,
                Out0 = out0,
                OutBitA = outBitA,
                RealPos = positionSplit.Length > 1 ? positionSplit[1].Trim() : string.Empty
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "解析 IO 狀態時發生異常: {Response}", response);
            return null;
        }
    }
}

/// <summary>
/// 手臂 IO 狀態結果
/// </summary>
public class RobotIoStatusResult
{
    public int In0 { get; set; }
    public int In1 { get; set; }
    public int InBitA { get; set; }
    public int Out0 { get; set; }
    public int OutBitA { get; set; }
    public string RealPos { get; set; } = string.Empty;

    /// <summary>
    /// 取得指定輸入端口的值 (0-15)
    /// </summary>
    public bool GetInputValue(int portNumber)
    {
        if (portNumber < 0) return false;
        if (portNumber < 16)
        {
            return (In0 & (1 << portNumber)) != 0;
        }
        return false;
    }

    /// <summary>
    /// 取得指定輸出端口的值 (0-15)
    /// </summary>
    public bool GetOutputValue(int portNumber)
    {
        if (portNumber < 0 || portNumber >= 16) return false;
        return (Out0 & (1 << portNumber)) != 0;
    }
}

/// <summary>
/// Robot IO 錯誤事件參數（用於彈出復歸對話框）
/// </summary>
public class RobotIoErrorEventArgs : EventArgs
{
    /// <summary>
    /// 錯誤訊息
    /// </summary>
    public string ErrorMessage { get; set; } = string.Empty;

    /// <summary>
    /// IN0 狀態（夾爪開）
    /// </summary>
    public bool In0 { get; set; }

    /// <summary>
    /// IN1 狀態（夾爪閉）
    /// </summary>
    public bool In1 { get; set; }

    /// <summary>
    /// IN2 狀態（旋轉原位）
    /// </summary>
    public bool In2 { get; set; }

    /// <summary>
    /// IN3 狀態（旋轉到位）
    /// </summary>
    public bool In3 { get; set; }

    /// <summary>
    /// IN4 狀態（有料）
    /// </summary>
    public bool In4 { get; set; }
}