using System.Net.Sockets;
using System.Text;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Controllers;

/// <summary>
/// Background.prg TCP Client（Port 57010, SPEL+ 通道 #203）
/// 負責：IO 讀寫、狀態查詢、點位管理
/// 動作指令（Motor/Move/Jog）委派給 IRobotActionClient（Foreground.prg Port 57020）
///
/// Background.prg 協定：
/// 送出: "Cmd,p1,p2,...,p15\r\n"
/// 回應: "Cmd, data1, data2, ..." (CSV 格式)
/// </summary>
public class EpsonRC70TcpController : IEpsonRobotController, IDisposable
{
    private readonly ILogger<EpsonRC70TcpController> _logger;
    private readonly IRobotActionClient? _actionClient;
    private readonly string _ipAddress;
    private readonly int _port;
    private readonly int _connectionTimeout;

    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private bool _isConnected;
    private readonly SemaphoreSlim _commandSemaphore = new(1, 1);

    // IO 快取：避免每個 bit 都發一次 TCP
    private int _cachedInput0;
    private int _cachedInput1;
    private int _cachedOutput0;
    private int _cachedOutput1;
    private DateTime _lastIoReadTime = DateTime.MinValue;
    private const int IoCacheTtlMs = 200; // 200ms 快取有效期

    public EpsonRC70TcpController(
        IConfiguration configuration,
        ILogger<EpsonRC70TcpController> logger,
        IRobotActionClient? actionClient = null)
    {
        _logger = logger;
        _actionClient = actionClient;
        _ipAddress = configuration["DeviceSettings:EpsonRobot:IPAddress"] ?? "192.168.0.100";
        _port = configuration.GetValue<int>("DeviceSettings:EpsonRobot:BackgroundPort",
                configuration.GetValue<int>("DeviceSettings:EpsonRobot:Port", 57010));
        _connectionTimeout = configuration.GetValue<int>("DeviceSettings:EpsonRobot:ConnectionTimeout", 15000);
    }

    public bool IsConnected => _isConnected && _tcpClient?.Connected == true;

    // ===================== 連線管理 =====================

    public async Task<ActionResult> ConnectAsync()
    {
        try
        {
            if (IsConnected)
            {
                _logger.LogInformation("已連接到 Background TCP Server (Port {Port})", _port);
                return ActionResult.Success();
            }

            _logger.LogInformation("開始連接 Background TCP Server {IP}:{Port}...", _ipAddress, _port);

            _tcpClient = new TcpClient();
            _tcpClient.ReceiveTimeout = _connectionTimeout;
            _tcpClient.SendTimeout = _connectionTimeout;

            var connectTask = _tcpClient.ConnectAsync(_ipAddress, _port);
            var timeoutTask = Task.Delay(_connectionTimeout);

            var completedTask = await Task.WhenAny(connectTask, timeoutTask);

            if (completedTask == timeoutTask)
            {
                _tcpClient?.Close();
                return ActionResult.Failure("連接超時");
            }

            if (!_tcpClient.Connected)
            {
                return ActionResult.Failure("TCP連接失敗");
            }

            _stream = _tcpClient.GetStream();
            _isConnected = true;

            _logger.LogInformation("Background TCP Server 連接成功 ({IP}:{Port})", _ipAddress, _port);

            // 測試連接
            var testResult = await SendBgCommandAsync("TestMsg");
            if (testResult.Success && testResult.Response.Contains("203,OK"))
            {
                _logger.LogInformation("[203] 連線測試通過");
            }
            else
            {
                _logger.LogWarning("[203] 連線測試失敗，但保持連接: {Response}", testResult.Response);
            }

            // 設定機器人類型
            // ┌─────────────────────────────────────────────────────────────────┐
            // │ 四軸 SCARA: "Four_Axis"                                          │
            // │ 六軸垂直多關節: "Six_Axis"                                        │
            // │                                                                   │
            // │ 切換六軸時需同步修改：                                             │
            // │ 1. JogAsync() 中 Move_Point 需傳完整 Direction (如 "RANF")        │
            // │ 2. Foreground.prg Move_Point 的 Six_Axis 分支會用到               │
            // │    Elbow (A/B) 和 Wrist (F/NF) 參數                               │
            // └─────────────────────────────────────────────────────────────────┘
            await SendBgCommandAsync("Set_Robot_Type", "Six_Axis");

            return ActionResult.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接 Background TCP Server 時發生異常");
            await DisconnectAsync();
            return ActionResult.Failure($"連接異常: {ex.Message}");
        }
    }

    public async Task<ActionResult> ConnectAsync(string controllerName, int port)
    {
        // 相容舊介面，直接呼叫預設連線
        return await ConnectAsync();
    }

    public async Task<ActionResult> DisconnectAsync()
    {
        try
        {
            _isConnected = false;

            _stream?.Close();
            _stream?.Dispose();
            _stream = null;

            _tcpClient?.Close();
            _tcpClient?.Dispose();
            _tcpClient = null;

            _logger.LogInformation("Background TCP Server 連接已斷開");
            return ActionResult.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開 Background TCP Server 時發生異常");
            return ActionResult.Failure($"斷開連接異常: {ex.Message}");
        }
    }

    // ===================== 前景程式控制（Background.prg #203）=====================

    /// <summary>
    /// 啟動前景程式（RC 執行 StartMain main，開啟 #202 Server）
    /// </summary>
    public async Task<ActionResult> StartMainProgramAsync()
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            _logger.LogInformation("啟動前景程式 (StartMain main)...");
            var result = await SendBgCommandAsync("Main_Program_Start");

            if (result.Success && result.Response.Contains("Main_Program_Start,1"))
            {
                _logger.LogInformation("前景程式已啟動，#202 Server 已開啟");
                return ActionResult.Success();
            }

            _logger.LogWarning("啟動前景程式失敗: {Response}", result.Response);
            return ActionResult.Failure($"啟動前景程式失敗: {result.Response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "啟動前景程式時發生異常");
            return ActionResult.Failure($"啟動前景程式異常: {ex.Message}");
        }
    }

    /// <summary>
    /// 暫停前景程式（RC 執行 Halt main）
    /// </summary>
    public async Task<ActionResult> PauseMainProgramAsync()
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            _logger.LogInformation("暫停前景程式 (Halt main)...");
            var result = await SendBgCommandAsync("Main_Program_Pause");

            if (result.Success && result.Response.Contains("Main_Program_Pause,1"))
            {
                _logger.LogInformation("前景程式已暫停");
                return ActionResult.Success();
            }

            return ActionResult.Failure($"暫停前景程式失敗: {result.Response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "暫停前景程式時發生異常");
            return ActionResult.Failure($"暫停前景程式異常: {ex.Message}");
        }
    }

    /// <summary>
    /// 繼續前景程式（RC 執行 Resume main）
    /// </summary>
    public async Task<ActionResult> ResumeMainProgramAsync()
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            _logger.LogInformation("繼續前景程式 (Resume main)...");
            var result = await SendBgCommandAsync("Main_Program_Resume");

            if (result.Success && result.Response.Contains("Main_Program_Resume,1"))
            {
                _logger.LogInformation("前景程式已繼續");
                return ActionResult.Success();
            }

            return ActionResult.Failure($"繼續前景程式失敗: {result.Response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "繼續前景程式時發生異常");
            return ActionResult.Failure($"繼續前景程式異常: {ex.Message}");
        }
    }

    /// <summary>
    /// 關閉前景程式的 TCP Port（RC 執行 CloseNet #202）
    /// </summary>
    public async Task<ActionResult> CloseMainPortAsync()
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            _logger.LogInformation("關閉前景程式 TCP Port (CloseNet #202)...");
            var result = await SendBgCommandAsync("Close_Main_Port");

            if (result.Success && result.Response.Contains("Close_Main_Port,1"))
            {
                _logger.LogInformation("前景程式 TCP Port 已關閉");
                return ActionResult.Success();
            }

            return ActionResult.Failure($"關閉前景程式 Port 失敗: {result.Response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "關閉前景程式 Port 時發生異常");
            return ActionResult.Failure($"關閉前景程式 Port 異常: {ex.Message}");
        }
    }

    // ===================== 馬達控制（委派 Foreground.prg）=====================

    public async Task<ActionResult> MotorOnAsync()
    {
        if (_actionClient == null || !_actionClient.IsConnected)
        {
            _logger.LogWarning("Foreground TCP 未連接，無法控制馬達");
            return ActionResult.Failure("Foreground TCP 未連接");
        }

        var success = await _actionClient.SetMotorOnAsync();
        return success ? ActionResult.Success() : ActionResult.Failure("馬達啟動失敗");
    }

    public async Task<ActionResult> MotorOffAsync()
    {
        if (_actionClient == null || !_actionClient.IsConnected)
        {
            _logger.LogWarning("Foreground TCP 未連接，無法控制馬達");
            return ActionResult.Failure("Foreground TCP 未連接");
        }

        var success = await _actionClient.SetMotorOffAsync();
        return success ? ActionResult.Success() : ActionResult.Failure("馬達關閉失敗");
    }

    // ===================== 動作指令（委派 Foreground.prg）=====================

    public async Task<ActionResult> HomeAsync()
    {
        // Foreground.prg 有 Move_PointN 可用，或直接委派
        if (_actionClient == null || !_actionClient.IsConnected)
            return ActionResult.Failure("Foreground TCP 未連接");

        var (success, response) = await _actionClient.SendActionAsync("Move_PointN", "Home1", "Go", "", "", "", "", "");
        return success ? ActionResult.Success() : ActionResult.Failure($"Home 失敗: {response}");
    }

    public async Task<ActionResult> MoveToPositionAsync(Position position)
    {
        if (_actionClient == null || !_actionClient.IsConnected)
            return ActionResult.Failure("Foreground TCP 未連接");

        var (success, response) = await _actionClient.SendActionAsync("Move_Point",
            "Go",
            position.X.ToString("F3"), position.Y.ToString("F3"),
            position.Z.ToString("F3"), position.U.ToString("F3"),
            position.V.ToString("F3"), position.W.ToString("F3"),
            position.Hand.ToString(), position.Elbow, position.Wrist, "", "", "");
        return success ? ActionResult.Success() : ActionResult.Failure($"移動失敗: {response}");
    }

    public async Task<ActionResult> JogAsync(string axis, double distance)
    {
        try
        {
            // 先從 Background.prg 取得目前位置
            var currentPosResult = await GetCurrentPositionAsync();
            if (!currentPosResult.IsSuccess || currentPosResult.Data == null)
                return ActionResult.Failure("無法獲取當前位置進行JOG移動");

            if (_actionClient == null || !_actionClient.IsConnected)
                return ActionResult.Failure("Foreground TCP 未連接");

            var pos = currentPosResult.Data;
            double targetX = pos.X, targetY = pos.Y, targetZ = pos.Z;
            double targetU = pos.U, targetV = pos.V, targetW = pos.W;

            switch (axis.ToUpper())
            {
                case "X": targetX += distance; break;
                case "Y": targetY += distance; break;
                case "Z": targetZ += distance; break;
                case "U": targetU += distance; break;
                case "V": targetV += distance; break;
                case "W": targetW += distance; break;
            }

            string unit = (axis.ToUpper() == "U" || axis.ToUpper() == "V" || axis.ToUpper() == "W") ? "deg" : "mm";
            _logger.LogInformation("JOG {Axis} {Distance}{Unit}: ({X:F2},{Y:F2},{Z:F2},{U:F2},{V:F2},{W:F2}) -> ({TX:F2},{TY:F2},{TZ:F2},{TU:F2},{TV:F2},{TW:F2})",
                axis, distance, unit, pos.X, pos.Y, pos.Z, pos.U, pos.V, pos.W, targetX, targetY, targetZ, targetU, targetV, targetW);

            // 透過 Foreground.prg Move_Point 移動
            // JOG 使用 "Go" 類型（不帶 /L /R），小距離移動不會造成 Hand flip
            // 參數順序: Type, CX, CY, CZ, CU, CV, CW, Hand, Elbow, Wrist, J1Flag, J4Flag, J6Flag
            var (success, response) = await _actionClient.SendActionAsync("Move_Point",
                "Go",
                targetX.ToString("F3"), targetY.ToString("F3"),
                targetZ.ToString("F3"), targetU.ToString("F3"),
                targetV.ToString("F3"), targetW.ToString("F3"),
                pos.Hand.ToString(), pos.Elbow, pos.Wrist, "", "", "");

            return success ? ActionResult.Success() : ActionResult.Failure($"JOG 移動失敗: {response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "JOG {Axis} {Distance} 時發生異常", axis, distance);
            return ActionResult.Failure($"JOG移動異常: {ex.Message}");
        }
    }

    public async Task<ActionResult> MoveToPointAsync(int pointNumber)
    {
        if (_actionClient == null || !_actionClient.IsConnected)
            return ActionResult.Failure("Foreground TCP 未連接");

        var (success, response) = await _actionClient.SendActionAsync("Move_PointN",
            $"P{pointNumber}", "Go", "", "", "", "", "");
        return success ? ActionResult.Success($"移動到 P{pointNumber} 完成") : ActionResult.Failure($"移動失敗: {response}");
    }

    public async Task<ActionResult> JumpToPointAsync(int pointNumber)
    {
        if (_actionClient == null || !_actionClient.IsConnected)
            return ActionResult.Failure("Foreground TCP 未連接");

        var (success, response) = await _actionClient.SendActionAsync("Move_PointN",
            $"P{pointNumber}", "Jump", "", "", "", "", "");
        return success ? ActionResult.Success($"JUMP 到 P{pointNumber} 完成") : ActionResult.Failure($"JUMP 失敗: {response}");
    }

    // ===================== IO 控制（Background.prg #203）=====================

    public async Task<ActionResult> SetOutputAsync(int outputNumber, bool value)
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            _logger.LogInformation("設置輸出 OUT{OutputNumber} = {Value}", outputNumber, value);
            var result = await SendBgCommandAsync("Set_Output", outputNumber.ToString(), value ? "1" : "0");

            if (result.Success)
            {
                return ActionResult.Success($"輸出 OUT{outputNumber} 已設為 {value}");
            }
            return ActionResult.Failure($"設置輸出失敗: {result.Response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設置輸出失敗");
            return ActionResult.Failure($"設置輸出失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<bool>> GetInputAsync(int inputNumber)
    {
        if (!IsConnected)
            return ActionResult<bool>.Failure("Background TCP 未連接");

        try
        {
            // 使用快取：200ms 內重複呼叫不再發 TCP
            if ((DateTime.Now - _lastIoReadTime).TotalMilliseconds > IoCacheTtlMs)
            {
                var result = await SendBgCommandAsync("Get_IO_Input");
                if (result.Success)
                {
                    // 回應格式: "Get_IO_Input, {In(0)}, {In(1)}"
                    var parts = result.Response.Split(',');
                    if (parts.Length >= 3)
                    {
                        int.TryParse(parts[1].Trim(), out _cachedInput0);
                        int.TryParse(parts[2].Trim(), out _cachedInput1);
                        _lastIoReadTime = DateTime.Now;
                    }
                }
                else
                {
                    return ActionResult<bool>.Failure($"讀取輸入失敗: {result.Response}");
                }
            }

            // 從快取的 word 值提取 bit
            // In(0) = bit 0~15, In(1) = bit 16~31
            int word = inputNumber < 16 ? _cachedInput0 : _cachedInput1;
            int bitIndex = inputNumber < 16 ? inputNumber : inputNumber - 16;
            bool bitValue = ((word >> bitIndex) & 1) == 1;

            return ActionResult<bool>.Success(bitValue, $"輸入 IN{inputNumber} = {bitValue}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取輸入失敗");
            return ActionResult<bool>.Failure($"讀取輸入失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> WaitForInputAsync(int inputNumber, bool expectedValue, int timeoutMs = 10000)
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            var startTime = DateTime.Now;
            while ((DateTime.Now - startTime).TotalMilliseconds < timeoutMs)
            {
                // 強制刷新快取
                _lastIoReadTime = DateTime.MinValue;
                var result = await GetInputAsync(inputNumber);
                if (result.IsSuccess && result.Data == expectedValue)
                    return ActionResult.Success($"輸入 IN{inputNumber} 已達到預期值");
                await Task.Delay(100);
            }
            return ActionResult.Failure($"等待輸入 IN{inputNumber} 超時");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "等待輸入失敗");
            return ActionResult.Failure($"等待輸入失敗: {ex.Message}");
        }
    }

    // ===================== 位置/狀態查詢（Background.prg #203）=====================

    public async Task<ActionResult<Position>> GetCurrentPositionAsync()
    {
        try
        {
            var result = await SendBgCommandAsync("Get_Point");
            if (!result.Success)
                return ActionResult<Position>.Failure("無法獲取位置");

            // 回應格式 (Six_Axis): "Get_Point, X, Y, Z, U, V, W, Hand, Elbow, Wrist, J1Flag, J4Flag, J6Flag"
            var parts = result.Response.Split(',');
            if (parts.Length >= 7)
            {
                if (double.TryParse(parts[1].Trim(), out double x) &&
                    double.TryParse(parts[2].Trim(), out double y) &&
                    double.TryParse(parts[3].Trim(), out double z) &&
                    double.TryParse(parts[4].Trim(), out double u) &&
                    double.TryParse(parts[5].Trim(), out double v) &&
                    double.TryParse(parts[6].Trim(), out double w))
                {
                    var position = new Position { X = x, Y = y, Z = z, U = u, V = v, W = w };

                    // 六軸額外解析 Hand, Elbow, Wrist (parts[7], parts[8], parts[9])
                    if (parts.Length >= 10)
                    {
                        if (int.TryParse(parts[7].Trim(), out int hand))
                            position.Hand = hand;
                        position.Elbow = parts[8].Trim();
                        position.Wrist = parts[9].Trim();
                    }

                    return ActionResult<Position>.Success(position);
                }
            }

            _logger.LogWarning("無法解析位置回應: {Response}", result.Response);
            return ActionResult<Position>.Failure("無法解析位置資料");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "獲取當前位置時發生異常");
            return ActionResult<Position>.Failure($"獲取位置異常: {ex.Message}");
        }
    }

    public async Task<DeviceStatus> GetStatusAsync()
    {
        try
        {
            var result = await SendBgCommandAsync("Get_Status");

            // 回應格式: "Get_Status, Motor, Teach, EMG, Error, Auto, CtrlInfo"
            bool isReady = false;
            bool hasError = false;

            if (result.Success)
            {
                var parts = result.Response.Split(',');
                if (parts.Length >= 6)
                {
                    bool motorOn = parts[1].Trim() == "1";
                    bool errorOn = parts[4].Trim() == "1";
                    isReady = motorOn && !errorOn;
                    hasError = errorOn;
                }
            }

            return new DeviceStatus
            {
                DeviceName = "RC70 Robot",
                DeviceType = DeviceType.EpsonRobot,
                IsConnected = IsConnected,
                IsReady = isReady,
                HasError = hasError,
                LastUpdateTime = DateTime.Now,
                ErrorMessage = result.Success ? "" : result.Response
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "獲取設備狀態時發生異常");
            return new DeviceStatus
            {
                DeviceName = "RC70 Robot",
                DeviceType = DeviceType.EpsonRobot,
                IsConnected = false,
                IsReady = false,
                HasError = true,
                LastUpdateTime = DateTime.Now,
                ErrorMessage = ex.Message
            };
        }
    }

    // ===================== 點位管理（Background.prg #203）=====================

    public async Task<ActionResult<List<Position>>> GetAllPointsAsync(int startPoint = 0, int count = 100)
    {
        if (!IsConnected)
            return ActionResult<List<Position>>.Failure("Background TCP 未連接");

        var positions = new List<Position>();
        _logger.LogInformation("開始讀取點位 P{Start} ~ P{End}...", startPoint, startPoint + count - 1);

        for (int i = startPoint; i < startPoint + count; i++)
        {
            try
            {
                var result = await GetPointAsync(i);
                if (result.IsSuccess && result.Data != null)
                {
                    var pos = result.Data;
                    bool isDefined = !(pos.X == 0 && pos.Y == 0 && pos.Z == 0);
                    if (isDefined)
                    {
                        positions.Add(pos);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug("點位 P{PointNumber} 讀取失敗: {Message}", i, ex.Message);
            }
        }

        _logger.LogInformation("讀取完成，共 {Count} 個有效點位", positions.Count);
        return ActionResult<List<Position>>.Success(positions);
    }

    public async Task<ActionResult<Position>> GetPointAsync(int pointNumber)
    {
        if (!IsConnected)
            return ActionResult<Position>.Failure("Background TCP 未連接");

        try
        {
            var result = await SendBgCommandAsync("Get_PointN", pointNumber.ToString());
            if (!result.Success)
                return ActionResult<Position>.Failure("讀取點位失敗");

            // 回應格式 (Six_Axis): "Get_PointN, {n}, X, Y, Z, U, V, W, Hand, Elbow, Wrist, J1Flag, J4Flag, J6Flag"
            var parts = result.Response.Split(',');
            if (parts.Length >= 8)
            {
                if (double.TryParse(parts[2].Trim(), out double x) &&
                    double.TryParse(parts[3].Trim(), out double y) &&
                    double.TryParse(parts[4].Trim(), out double z) &&
                    double.TryParse(parts[5].Trim(), out double u) &&
                    double.TryParse(parts[6].Trim(), out double v) &&
                    double.TryParse(parts[7].Trim(), out double w))
                {
                    var pos = new Position
                    {
                        PointNumber = pointNumber,
                        Name = $"P{pointNumber}",
                        X = x, Y = y, Z = z, U = u, V = v, W = w,
                        IsDefined = true,
                        Type = PositionType.PresetPosition
                    };

                    // 六軸額外解析 Hand, Elbow, Wrist (parts[8], parts[9], parts[10])
                    if (parts.Length >= 11)
                    {
                        if (int.TryParse(parts[8].Trim(), out int hand))
                            pos.Hand = hand;
                        pos.Elbow = parts[9].Trim();
                        pos.Wrist = parts[10].Trim();
                    }

                    return ActionResult<Position>.Success(pos);
                }
            }

            return ActionResult<Position>.Failure("無法解析點位資料");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取點位 P{PointNumber} 失敗", pointNumber);
            return ActionResult<Position>.Failure($"讀取點位失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SetPointAsync(Position position)
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            // Background.prg Set_PointN: Number, Name, CX, CY, CZ, CU, CV, CW
            var result = await SendBgCommandAsync("Set_PointN",
                position.PointNumber.ToString(),
                position.Name ?? $"P{position.PointNumber}",
                position.X.ToString("F3"),
                position.Y.ToString("F3"),
                position.Z.ToString("F3"),
                position.U.ToString("F3"),
                position.V.ToString("F3"),
                position.W.ToString("F3"));

            if (result.Success)
            {
                _logger.LogInformation("更新點位 P{PointNumber}: X={X:F3}, Y={Y:F3}, Z={Z:F3}, U={U:F3}, V={V:F3}, W={W:F3}",
                    position.PointNumber, position.X, position.Y, position.Z, position.U, position.V, position.W);
                return ActionResult.Success($"點位 P{position.PointNumber} 更新成功");
            }

            return ActionResult.Failure($"更新點位失敗: {result.Response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "更新點位 P{PointNumber} 失敗", position.PointNumber);
            return ActionResult.Failure($"更新點位失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> TeachPointAsync(int pointNumber, string? name = null)
    {
        if (!IsConnected)
            return ActionResult.Failure("Background TCP 未連接");

        try
        {
            // 先取得目前位置，再用 Set_PointN 儲存
            var posResult = await GetCurrentPositionAsync();
            if (!posResult.IsSuccess || posResult.Data == null)
                return ActionResult.Failure("無法獲取當前位置");

            var pos = posResult.Data;
            pos.PointNumber = pointNumber;
            pos.Name = name ?? $"P{pointNumber}";

            return await SetPointAsync(pos);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "教導點位 P{PointNumber} 失敗", pointNumber);
            return ActionResult.Failure($"教導點位失敗: {ex.Message}");
        }
    }

    // ===================== 其他介面方法 =====================

    public async Task<ActionResult> SetSpeedAsync(double speed)
    {
        if (_actionClient == null || !_actionClient.IsConnected)
            return ActionResult.Failure("Foreground TCP 未連接");

        var success = await _actionClient.SetSpeedFactorAsync((int)speed);
        return success ? ActionResult.Success() : ActionResult.Failure("設定速度失敗");
    }

    public async Task<ActionResult> PickAsync(Position position)
    {
        return await MoveToPositionAsync(position);
    }

    public async Task<ActionResult> PlaceAsync(Position position)
    {
        return await MoveToPositionAsync(position);
    }

    public async Task<ActionResult> ExecuteFunctionAsync(string functionName)
    {
        if (_actionClient == null || !_actionClient.IsConnected)
            return ActionResult.Failure("Foreground TCP 未連接");

        var (success, response) = await _actionClient.SendActionAsync(functionName);
        return success ? ActionResult.Success() : ActionResult.Failure($"執行函式失敗: {response}");
    }

    public async Task<ActionResult> RunFunctionAsync(string functionName)
    {
        return await ExecuteFunctionAsync(functionName);
    }

    public async Task<ActionResult<string>> ReceiveMessageAsync(int timeoutMs = 30000)
    {
        try
        {
            if (!IsConnected || _stream == null || !_stream.CanRead)
                return ActionResult<string>.Failure("TCP連接無效");

            var cts = new CancellationTokenSource(timeoutMs);
            byte[] buffer = new byte[4096];
            int bytesRead = await _stream.ReadAsync(buffer, cts.Token);

            if (bytesRead == 0)
            {
                _isConnected = false;
                return ActionResult<string>.Failure("TCP連接中斷");
            }

            string response = Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
            _logger.LogInformation("[203] 收到訊息: {Response}", response);
            return ActionResult<string>.Success(response);
        }
        catch (OperationCanceledException)
        {
            return ActionResult<string>.Failure("接收訊息超時");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "接收訊息時發生異常");
            _isConnected = false;
            return ActionResult<string>.Failure($"接收訊息異常: {ex.Message}");
        }
    }

    public async Task<ActionResult> SendMessageAsync(string message)
    {
        await _commandSemaphore.WaitAsync();
        try
        {
            if (!IsConnected || _stream == null || !_stream.CanWrite)
                return ActionResult.Failure("TCP連接無效");

            byte[] data = Encoding.ASCII.GetBytes(message + "\r\n");
            await _stream.WriteAsync(data);
            await _stream.FlushAsync();
            return ActionResult.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "發送訊息失敗: {Message}", message);
            _isConnected = false;
            return ActionResult.Failure($"發送訊息失敗: {ex.Message}");
        }
        finally
        {
            _commandSemaphore.Release();
        }
    }

    // ===================== Background.prg 通訊核心 =====================

    /// <summary>
    /// 發送命令到 Background.prg (#203) 並等待回應
    /// 格式: "Cmd,p1,p2,...,p15\r\n"
    /// </summary>
    private async Task<(bool Success, string Response)> SendBgCommandAsync(string command, params string[] parameters)
    {
        await _commandSemaphore.WaitAsync();

        try
        {
            if (!IsConnected || _stream == null || !_stream.CanRead || !_stream.CanWrite)
            {
                _isConnected = false;
                return (false, "連接無效");
            }

            // 組裝命令：Cmd,p1,p2,...,p15（不足的用空字串填充）
            const int maxParams = 15;
            var parts = new string[maxParams + 1];
            parts[0] = command;
            for (int i = 0; i < maxParams; i++)
            {
                parts[i + 1] = i < parameters.Length ? parameters[i] : "";
            }
            string fullCommand = string.Join(",", parts);

            _logger.LogDebug("[203] 發送: {Command}", fullCommand);

            // 發送
            byte[] data = Encoding.ASCII.GetBytes(fullCommand + "\r\n");
            await _stream.WriteAsync(data);
            await _stream.FlushAsync();

            // 接收回應（10 秒超時）
            using var cts = new CancellationTokenSource(10000);
            byte[] buffer = new byte[4096];
            int bytesRead;

            try
            {
                bytesRead = await _stream.ReadAsync(buffer, cts.Token);
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("[203] 命令超時: {Command}", command);
                return (false, "命令超時");
            }

            if (bytesRead == 0)
            {
                _logger.LogWarning("[203] TCP 連接中斷");
                _isConnected = false;
                return (false, "TCP連接中斷");
            }

            string response = Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
            _logger.LogDebug("[203] 收到: {Response}", response);

            // 檢查是否為 NG 回應
            if (response.Contains(",203,NG"))
            {
                _logger.LogWarning("[203] 未知命令: {Command}", command);
                return (false, "未知命令");
            }

            // 檢查回應是否以命令名開頭
            if (response.StartsWith(command))
            {
                return (true, response);
            }

            _logger.LogWarning("[203] 非預期回應: {Response}，指令: {Command}", response, command);
            return (false, response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[203] 發送命令時發生異常: {Command}", command);
            _isConnected = false;
            return (false, $"異常: {ex.Message}");
        }
        finally
        {
            _commandSemaphore.Release();
        }
    }

    public void Dispose()
    {
        DisconnectAsync().GetAwaiter().GetResult();
        _commandSemaphore?.Dispose();
    }
}
