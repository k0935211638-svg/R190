using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Controllers;

public class SimplePlcController
{
    private readonly ILogger<SimplePlcController> _logger;
    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private bool _isConnected;
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    public bool IsConnected => _isConnected;

    public SimplePlcController(ILogger<SimplePlcController> logger)
    {
        _logger = logger;
    }

    // ===================== 連線 =====================
    public async Task<bool> ConnectAsync(string ipAddress = "192.168.10.108", int port = 8501)
    {
        try
        {
            _logger.LogInformation("🔌 開始連接PLC: {IP}:{Port}", ipAddress, port);

            _tcpClient = new TcpClient();
            _tcpClient.ReceiveTimeout = 5000;
            _tcpClient.SendTimeout = 5000;

            await _tcpClient.ConnectAsync(ipAddress, port);
            _stream = _tcpClient.GetStream();
            _isConnected = true;

            _logger.LogInformation("✅ PLC連接成功: {IP}:{Port}", ipAddress, port);

            var testResult = await TestConnectionAsync();
            if (!testResult)
            {
                _logger.LogWarning("⚠️ PLC連接測試失敗，可能通訊協議不正確");
            }

            return true;
        }
        catch (SocketException ex)
        {
            _logger.LogError("❌ 網路連接失敗: {Message} (錯誤碼: {Code})", ex.Message, ex.ErrorCode);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ PLC連接失敗: {Message}", ex.Message);
            return false;
        }
    }

    private async Task<bool> TestConnectionAsync()
    {
        try
        {
            var resp = await SendCommandAsync("RDS EM5100 0001");
            return !string.IsNullOrWhiteSpace(resp);
        }
        catch (Exception ex)
        {
            _logger.LogWarning("測試連接時發生錯誤: {Message}", ex.Message);
            return false;
        }
    }

    public Task DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("🔌 斷開PLC連接");
            _stream?.Close();
            _tcpClient?.Close();
            _isConnected = false;
            _logger.LogInformation("✅ PLC已斷開連接");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ 斷開連接時發生錯誤: {Message}", ex.Message);
        }
        return Task.CompletedTask;
    }

    // ===================== 寫入 =====================

    /// <summary>絕對寫：整個 16bit 直接覆蓋</summary>
    public async Task<bool> WriteEmWordAsync(string emAddress, ushort value)
    {
        if (!EnsureConnected()) return false;
        string resp = await SendCommandAsync($"WRS {emAddress} 0001 {value}");
        if (IsOk(resp))
        {
            _logger.LogInformation("✅ 寫入 {EM} = 0x{Val:X4} ({Dec})", emAddress, value, value);
            return true;
        }
        _logger.LogError("❌ PLC回應錯誤: {Response}", resp);
        return false;
    }

    // ===================== 讀取 =====================

    public async Task<(bool Success, int Value)> ReadEmWordAsync(string emAddress)
    {
        if (!EnsureConnected()) return (false, 0);

        try
        {
            string resp = await SendCommandAsync($"RDS {emAddress} 0001");
            _logger.LogDebug("📥 讀取 {Address} 回應: {Response}", emAddress, resp);

            if (int.TryParse(resp, System.Globalization.NumberStyles.HexNumber, null, out int value))
            {
                _logger.LogDebug("✅ 成功讀取 {Address} = 0x{Value:X4} ({Value})", emAddress, value, value);
                return (true, value);
            }
            _logger.LogError("❌ 讀取回應格式錯誤: {Response}", resp);
            return (false, 0);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取EM地址時發生錯誤: {Address}", emAddress);
            return (false, 0);
        }
    }

    // 直接回傳十六進制字串的讀取方法
    public async Task<(bool Success, string HexValue)> ReadEmWordHexStringAsync(string emAddress)
    {
        if (!EnsureConnected()) return (false, "");

        try
        {
            string resp = await SendCommandAsync($"RDS {emAddress} 0001");
            _logger.LogDebug("📥 讀取 {Address} 回應: {Response}", emAddress, resp);

            // 驗證回應是否為有效的十六進制字串
            if (!string.IsNullOrWhiteSpace(resp) && IsValidHexString(resp))
            {
                _logger.LogDebug("✅ 成功讀取 {Address} = 0x{HexValue}", emAddress, resp);
                return (true, resp.ToUpper());
            }
            _logger.LogError("❌ 讀取回應格式錯誤: {Response}", resp);
            return (false, "");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取EM地址時發生錯誤: {Address}", emAddress);
            return (false, "");
        }
    }

    // ===================== 工具方法 =====================

    private static bool IsOk(string resp) => resp.Equals("OK", StringComparison.OrdinalIgnoreCase);

    private static bool IsValidHexString(string str)
    {
        foreach (char c in str)
        {
            if (!"0123456789ABCDEFabcdef".Contains(c))
                return false;
        }
        return true;
    }

    private bool EnsureConnected()
    {
        if (!_isConnected || _stream == null)
        {
            _logger.LogWarning("PLC未連接");
            return false;
        }
        return true;
    }

    // ===================== 通訊底層 =====================

    public async Task<string> SendCommandAsync(string command)
    {
        if (_stream == null) throw new InvalidOperationException("Stream未初始化");
        await _ioLock.WaitAsync();
        try
        {
            string cmd = command.EndsWith("\r\n", StringComparison.Ordinal) ? command : (command + "\r\n");
            byte[] bytes = Encoding.ASCII.GetBytes(cmd);
            _logger.LogDebug("➡️ {CMD}", command);
            await _stream.WriteAsync(bytes, 0, bytes.Length);

            string line = await ReadLineAsync(_stream);
            _logger.LogDebug("⬅️ {RESP}", line);
            return line.Trim();
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private static async Task<string> ReadLineAsync(NetworkStream stream, int maxLen = 1024)
    {
        var sb = new StringBuilder();
        var buffer = new byte[128];

        while (sb.Length < maxLen)
        {
            int n = await stream.ReadAsync(buffer, 0, buffer.Length);
            if (n <= 0) break;

            string chunk = Encoding.ASCII.GetString(buffer, 0, n);
            sb.Append(chunk);

            int idx = sb.ToString().IndexOf("\r\n", StringComparison.Ordinal);
            if (idx >= 0)
            {
                return sb.ToString(0, idx);
            }
        }
        return sb.ToString();
    }
}
