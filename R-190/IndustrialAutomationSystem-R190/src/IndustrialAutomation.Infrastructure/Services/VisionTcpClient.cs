using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

/// <summary>
/// LabVIEW 視覺 TCP 客戶端
/// 連線同一台電腦的 LabVIEW TCP Server (預設 127.0.0.1:9999)
/// 編碼: UTF-8
/// </summary>
public class VisionTcpClient : IVisionTcpClient, IDisposable
{
    private readonly ILogger<VisionTcpClient> _logger;
    private TcpClient? _tcpClient;
    private NetworkStream? _stream;
    private bool _isConnected;
    private readonly SemaphoreSlim _commandSemaphore = new(1, 1);

    public VisionTcpClient(ILogger<VisionTcpClient> logger)
    {
        _logger = logger;
    }

    public bool IsConnected => _isConnected && _tcpClient?.Connected == true;

    public async Task<bool> ConnectAsync(string ip = "127.0.0.1", int port = 9999)
    {
        try
        {
            if (IsConnected)
            {
                _logger.LogInformation("已連接到 LabVIEW Vision ({IP}:{Port})", ip, port);
                return true;
            }

            _logger.LogInformation("連接 LabVIEW Vision {IP}:{Port}...", ip, port);

            _tcpClient = new TcpClient();
            _tcpClient.ReceiveTimeout = 30000;
            _tcpClient.SendTimeout = 10000;

            var connectTask = _tcpClient.ConnectAsync(ip, port);
            var timeoutTask = Task.Delay(10000);

            var completedTask = await Task.WhenAny(connectTask, timeoutTask);
            if (completedTask == timeoutTask)
            {
                _tcpClient?.Close();
                _logger.LogWarning("連接 LabVIEW 超時 ({IP}:{Port})", ip, port);
                return false;
            }

            if (!_tcpClient.Connected)
            {
                _logger.LogWarning("LabVIEW 連接失敗");
                return false;
            }

            _stream = _tcpClient.GetStream();
            _isConnected = true;

            _logger.LogInformation("LabVIEW Vision 連接成功 ({IP}:{Port})", ip, port);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接 LabVIEW 時發生異常");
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

            _logger.LogInformation("LabVIEW Vision 連接已斷開");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開 LabVIEW 時發生異常");
        }
    }

    public async Task<string?> SendCommandAsync(string command, int timeoutMs = 10000)
    {
        await _commandSemaphore.WaitAsync();
        try
        {
            if (!IsConnected || _stream == null)
            {
                _logger.LogWarning("LabVIEW TCP 連接無效");
                _isConnected = false;
                return null;
            }

            // 發送前清空接收緩衝區，避免讀到舊資料
            if (_stream.DataAvailable)
            {
                byte[] drainBuffer = new byte[4096];
                while (_stream.DataAvailable)
                {
                    await _stream.ReadAsync(drainBuffer);
                }
                _logger.LogInformation("[Vision] 已清空接收緩衝區");
            }

            _logger.LogInformation("[Vision TX] {Command}", command);

            byte[] data = Encoding.UTF8.GetBytes(command);
            await _stream.WriteAsync(data);
            await _stream.FlushAsync();

            using var cts = new CancellationTokenSource(timeoutMs);
            byte[] buffer = new byte[4096];
            int bytesRead = await _stream.ReadAsync(buffer, cts.Token);

            if (bytesRead == 0)
            {
                _logger.LogWarning("[Vision] TCP 連接已中斷");
                _isConnected = false;
                return null;
            }

            string rawResponse = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
            _logger.LogInformation("[Vision RX] {Response}", rawResponse);

            // 如果收到多筆回應（TCP buffer 累積），取最後一筆有效資料
            var lines = rawResponse.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            string response;
            if (lines.Length > 1)
            {
                response = lines[^1].Trim();
                _logger.LogWarning("[Vision] 收到 {Count} 筆回應，取最後一筆: {Last}", lines.Length, response);
            }
            else
            {
                response = rawResponse;
            }

            return response;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("[Vision] 命令超時: {Command}", command);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Vision] 通訊異常");
            _isConnected = false;
            return null;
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
