using System.Net.Sockets;
using System.Text;
using System.Threading;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Controllers;

/// <summary>
/// Foreground.prg TCP Client（Port 57020）
/// 負責動作指令：Move、自訂流程函式、馬達控制、速度設定
/// 通訊協定：CSV over TCP, CRLF 結尾
/// 送出: "Cmd,p1,p2,...,p15\r\n"
/// 回應: "Cmd,{結果},1" (成功) / "Cmd,{結果},0" (失敗) / "Cmd,202,NG" (未知命令)
/// </summary>
public class EpsonForegroundClient : IRobotActionClient, IDisposable
{
    private readonly ILogger<EpsonForegroundClient> _logger;
    private readonly string _ipAddress;
    private readonly int _port;
    private readonly int _connectionTimeout;

    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private bool _isConnected;
    private readonly SemaphoreSlim _commandSemaphore = new(1, 1);

    // Foreground.prg 命令最多 16 欄（Cmd + 15 個參數）
    private const int MaxParams = 15;

    public EpsonForegroundClient(IConfiguration configuration, ILogger<EpsonForegroundClient> logger)
    {
        _logger = logger;
        _ipAddress = configuration["DeviceSettings:EpsonRobot:IPAddress"] ?? "192.168.0.100";
        _port = configuration.GetValue<int>("DeviceSettings:EpsonRobot:ForegroundPort", 57020);
        _connectionTimeout = configuration.GetValue<int>("DeviceSettings:EpsonRobot:ConnectionTimeout", 15000);
    }

    public bool IsConnected => _isConnected && _tcpClient?.Connected == true;

    public async Task<bool> ConnectAsync()
    {
        try
        {
            if (IsConnected)
            {
                _logger.LogInformation("已連接到 Foreground TCP Server (Port {Port})", _port);
                return true;
            }

            _logger.LogInformation("開始連接 Foreground TCP Server {IP}:{Port}...", _ipAddress, _port);

            _tcpClient = new TcpClient();
            _tcpClient.ReceiveTimeout = _connectionTimeout;
            _tcpClient.SendTimeout = _connectionTimeout;

            var connectTask = _tcpClient.ConnectAsync(_ipAddress, _port);
            var timeoutTask = Task.Delay(_connectionTimeout);

            var completedTask = await Task.WhenAny(connectTask, timeoutTask);

            if (completedTask == timeoutTask)
            {
                _tcpClient?.Close();
                _logger.LogWarning("連接 Foreground TCP Server 超時 ({IP}:{Port})", _ipAddress, _port);
                return false;
            }

            if (!_tcpClient.Connected)
            {
                _logger.LogWarning("Foreground TCP Server 連接失敗");
                return false;
            }

            _stream = _tcpClient.GetStream();
            _isConnected = true;

            _logger.LogInformation("Foreground TCP Server 連接成功 ({IP}:{Port})", _ipAddress, _port);

            // 驗證連線
            var testResult = await TestConnectionAsync();
            if (!testResult)
            {
                _logger.LogWarning("Foreground TCP Server 連線驗證失敗，但保持連接");
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接 Foreground TCP Server 時發生異常");
            await DisconnectAsync();
            return false;
        }
    }

    public async Task DisconnectAsync()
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

            _logger.LogInformation("Foreground TCP Server 連接已斷開");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開 Foreground TCP Server 時發生異常");
        }
    }

    public async Task<(bool Success, string Response)> SendActionAsync(string command, params string[] parameters)
    {
        await _commandSemaphore.WaitAsync();

        try
        {
            if (!IsConnected || _stream == null || !_stream.CanRead || !_stream.CanWrite)
            {
                _logger.LogWarning("Foreground TCP 連接無效");
                _isConnected = false;
                return (false, "連接無效");
            }

            // 組裝命令：Cmd,p1,p2,...,p15 (不足的用空字串填充)
            var parts = new string[MaxParams + 1]; // Cmd + 15 params
            parts[0] = command;
            for (int i = 0; i < MaxParams; i++)
            {
                parts[i + 1] = i < parameters.Length ? parameters[i] : "";
            }
            string fullCommand = string.Join(",", parts);

            _logger.LogInformation("📤 [57020] 發送: {Command}", fullCommand);

            // 發送
            byte[] data = Encoding.ASCII.GetBytes(fullCommand + "\r\n");
            await _stream.WriteAsync(data);
            await _stream.FlushAsync();

            // TODO: 測試完改回原本的超時判斷（long-running 60s / 其他 10s）
            // 測試階段：所有命令不設超時
            int timeoutMs = Timeout.Infinite;

            // 接收回應
            using var cts = new CancellationTokenSource(timeoutMs);
            var response = await ReadResponseAsync(cts.Token);

            if (response == null)
            {
                _logger.LogWarning("❌ [57020] 讀取回應失敗: {Command}", command);
                return (false, "讀取回應失敗");
            }

            _logger.LogInformation("📩 [57020] 收到: {Response}", response);

            // 解析回應
            if (response.Contains("EPSON Robot Error Message"))
            {
                _logger.LogError("❌ [57020] RC 端錯誤: {Response}", response);
                return (false, response);
            }

            if (response.Contains(",202,NG"))
            {
                _logger.LogError("❌ [57020] 未知命令: {Command}", command);
                return (false, "未知命令");
            }

            // 檢查是否以命令名開頭
            if (response.StartsWith(command))
            {
                // 檢查最後一個欄位是否為 "1"（成功）或 "0"（失敗）
                var responseParts = response.Split(',');
                var lastPart = responseParts[^1].Trim();

                if (lastPart == "0")
                {
                    _logger.LogWarning("⚠️ [57020] 命令執行失敗: {Response}", response);
                    return (false, response);
                }

                // 成功（最後欄位是 "1" 或其他非 "0" 的資料）
                return (true, response);
            }

            // 非預期回應
            _logger.LogWarning("⚠️ [57020] 非預期回應: {Response}，指令: {Command}", response, command);
            return (false, response);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("⏰ [57020] 命令超時: {Command}", command);
            return (false, "命令超時");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [57020] 發送命令時發生異常: {Command}", command);
            _isConnected = false;
            return (false, $"異常: {ex.Message}");
        }
        finally
        {
            _commandSemaphore.Release();
        }
    }

    private async Task<string?> ReadResponseAsync(CancellationToken cancellationToken)
    {
        if (_stream == null) return null;

        try
        {
            byte[] buffer = new byte[4096];
            int bytesRead = await _stream.ReadAsync(buffer, cancellationToken);

            if (bytesRead == 0)
            {
                _logger.LogWarning("[57020] TCP 連接已中斷 - 讀取到 0 bytes");
                _isConnected = false;
                return null;
            }

            return Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
        }
        catch (OperationCanceledException)
        {
            throw; // 讓上層處理超時
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[57020] 讀取回應時發生異常");
            _isConnected = false;
            return null;
        }
    }

    // ===================== 馬達控制 =====================

    public async Task<bool> SetMotorOnAsync()
    {
        var (success, _) = await SendActionAsync("Set_Motor_ON");
        return success;
    }

    public async Task<bool> SetMotorOffAsync()
    {
        var (success, _) = await SendActionAsync("Set_Motor_OFF");
        return success;
    }

    // ===================== 速度設定 =====================

    public async Task<bool> SetSpeedFactorAsync(int factor)
    {
        var (success, _) = await SendActionAsync("Set_SpeedFactor", factor.ToString());
        return success;
    }

    public async Task<bool> SetPtpSpeedAsync(int speed, int accel, int decel)
    {
        var (success, _) = await SendActionAsync("Set_PTP_Speed", speed.ToString(), accel.ToString(), decel.ToString());
        return success;
    }

    // ===================== 動作指令 =====================

    public async Task<bool> MoveJointAsync(double j1, double j2, double j3, double j4, double j5, double j6)
    {
        var (success, _) = await SendActionAsync("Move_Joint",
            j1.ToString("F3"), j2.ToString("F3"), j3.ToString("F3"),
            j4.ToString("F3"), j5.ToString("F3"), j6.ToString("F3"));
        return success;
    }

    // ===================== 電池組裝動作 =====================

    public async Task<bool> GetBatteryAsync()
    {
        var (success, _) = await SendActionAsync("Get_Battery");
        return success;
    }

    public async Task<bool> PutBatteryAsync(string num)
    {
        var (success, _) = await SendActionAsync("Put_Battery", num);
        return success;
    }

    // ===================== 連線測試 =====================

    public async Task<bool> TestConnectionAsync()
    {
        try
        {
            var (success, response) = await SendActionAsync("TestMsg");
            if (success && response.Contains("TestMsg,202,OK"))
            {
                _logger.LogInformation("[57020] 連線測試通過");
                return true;
            }

            _logger.LogWarning("[57020] 連線測試失敗: {Response}", response);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[57020] 連線測試時發生異常");
            return false;
        }
    }

    // ===================== 狀態查詢 =====================

    /// <summary>
    /// 取得當前左右手位置
    /// </summary>
    /// <returns>EPSON 定義: 1=Righty(R), 2=Lefty(L), 0=失敗</returns>
    public async Task<int> GetHandAsync()
    {
        try
        {
            var (success, response) = await SendActionAsync("Get_Hand");
            if (success)
            {
                // 回應格式: "Get_Hand,{Hand},1"
                var parts = response.Split(',');
                if (parts.Length >= 2 && int.TryParse(parts[1].Trim(), out int hand))
                {
                    // EPSON Hand(): 1=Righty(R), 2=Lefty(L)
                    _logger.LogDebug("[57020] 當前 Hand: {Hand} ({Str})", hand, hand == 2 ? "L" : "R");
                    return hand;
                }
            }
            _logger.LogWarning("[57020] GetHand 失敗: {Response}", response);
            return 0; // 失敗
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[57020] GetHand 時發生異常");
            return 0;
        }
    }

    public void Dispose()
    {
        DisconnectAsync().GetAwaiter().GetResult();
        _commandSemaphore?.Dispose();
    }
}
