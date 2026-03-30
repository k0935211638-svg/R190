using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using System.Net.Sockets;
using System.Text;

namespace IndustrialAutomation.Infrastructure.Controllers;

public class KeyencePlcController : IPlcController, IDisposable
{
    private readonly ILogger<KeyencePlcController> _logger;
    private readonly Dictionary<int, bool> _digitalInputs = new();
    private readonly Dictionary<int, bool> _digitalOutputs = new();
    private readonly Dictionary<int, int> _wordRegisters = new();
    private bool _isConnected = false;
    private TcpClient? _tcpClient;
    private NetworkStream? _networkStream;
    private string? _ipAddress;
    private int _port;

    public KeyencePlcController(ILogger<KeyencePlcController> logger)
    {
        _logger = logger;
        InitializeIOMap();
    }

    public bool IsConnected => _isConnected;

    private void InitializeIOMap()
    {
        for (int i = 0; i < 32; i++)
        {
            _digitalInputs[i] = false;
            _digitalOutputs[i] = false;
            _wordRegisters[i] = 0;
        }
    }

    public async Task<ActionResult> ConnectAsync()
    {
        return await ConnectAsync("192.168.1.101", 8501);
    }

    public async Task<ActionResult> ConnectAsync(string ipAddress, int port)
    {
        try
        {
            _logger.LogInformation("開始連接 Keyence PLC {IpAddress}:{Port}", ipAddress, port);
            
            _ipAddress = ipAddress;
            _port = port;
            
            _tcpClient = new TcpClient();
            await _tcpClient.ConnectAsync(ipAddress, port);
            _networkStream = _tcpClient.GetStream();
            
            _isConnected = true;
            _logger.LogInformation("Keyence PLC 連接成功");
            
            return ActionResult.Success("Keyence PLC 連接成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Keyence PLC 連接失敗");
            _isConnected = false;
            _tcpClient?.Close();
            _tcpClient?.Dispose();
            _tcpClient = null;
            _networkStream = null;
            return ActionResult.Failure($"PLC 連接失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("斷開 Keyence PLC 連接");
            
            _networkStream?.Close();
            _tcpClient?.Close();
            _tcpClient?.Dispose();
            
            _networkStream = null;
            _tcpClient = null;
            _isConnected = false;
            
            _logger.LogInformation("Keyence PLC 已斷開");
            
            return ActionResult.Success("PLC 已斷開");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開 PLC 失敗");
            return ActionResult.Failure($"斷開失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> WriteDOAsync(int address, bool value)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("PLC 未連接");

            _logger.LogInformation("寫入 DO{Address}: {Value}", address, value);
            
            string command = $"WR DM{address:D4} {(value ? 1 : 0)}\r";
            var result = await SendCommandAsync(command);
            
            if (result.IsSuccess)
            {
                _digitalOutputs[address] = value;
                return ActionResult.Success($"DO{address} 設為 {value}");
            }
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "寫入 DO 失敗");
            return ActionResult.Failure($"寫入 DO{address} 失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<bool>> ReadDIAsync(int address)
    {
        try
        {
            if (!_isConnected)
                return new ActionResult<bool> { IsSuccess = false, Message = "PLC 未連接" };

            string command = $"RD DM{address:D4}\r";
            var result = await SendCommandAsync(command);
            
            if (result.IsSuccess && result.Data != null)
            {
                string response = result.Data.ToString()!;
                if (int.TryParse(response.Trim(), out int intValue))
                {
                    bool value = intValue != 0;
                    _digitalInputs[address] = value;
                    
                    _logger.LogDebug("讀取 DI{Address}: {Value}", address, value);
                    
                    return new ActionResult<bool>
                    {
                        IsSuccess = true,
                        Data = value,
                        Message = $"DI{address}: {value}"
                    };
                }
            }
            
            return new ActionResult<bool>
            {
                IsSuccess = false,
                Message = $"讀取 DI{address} 失敗: 無效回應"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取 DI 失敗");
            return new ActionResult<bool>
            {
                IsSuccess = false,
                Message = $"讀取 DI{address} 失敗: {ex.Message}"
            };
        }
    }

    public async Task<ActionResult> WriteWordAsync(int address, int value)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("PLC 未連接");

            _logger.LogInformation("寫入暫存器 D{Address}: {Value}", address, value);
            
            string command = $"WR DM{address:D4} {value}\r";
            var result = await SendCommandAsync(command);
            
            if (result.IsSuccess)
            {
                _wordRegisters[address] = value;
                return ActionResult.Success($"D{address} 設為 {value}");
            }
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "寫入暫存器失敗");
            return ActionResult.Failure($"寫入 D{address} 失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<int>> ReadWordAsync(int address)
    {
        try
        {
            if (!_isConnected)
                return new ActionResult<int> { IsSuccess = false, Message = "PLC 未連接" };

            string command = $"RD DM{address:D4}\r";
            var result = await SendCommandAsync(command);
            
            if (result.IsSuccess && result.Data != null)
            {
                string response = result.Data.ToString()!;
                if (int.TryParse(response.Trim(), out int value))
                {
                    _wordRegisters[address] = value;
                    
                    _logger.LogDebug("讀取暫存器 D{Address}: {Value}", address, value);
                    
                    return new ActionResult<int>
                    {
                        IsSuccess = true,
                        Data = value,
                        Message = $"D{address}: {value}"
                    };
                }
            }
            
            return new ActionResult<int>
            {
                IsSuccess = false,
                Message = $"讀取 D{address} 失敗: 無效回應"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取暫存器失敗");
            return new ActionResult<int>
            {
                IsSuccess = false,
                Message = $"讀取 D{address} 失敗: {ex.Message}"
            };
        }
    }

    public async Task<DeviceStatus> GetStatusAsync()
    {
        await Task.Delay(50);
        
        return new DeviceStatus
        {
            DeviceName = "Keyence PLC",
            DeviceType = DeviceType.KeyencePLC,
            IsConnected = _isConnected,
            IsReady = _isConnected,
            HasError = false,
            ErrorMessage = string.Empty,
            LastUpdateTime = DateTime.Now,
            Properties = new Dictionary<string, object>
            {
                { "ConnectedInputs", _digitalInputs.Count(kv => kv.Value) },
                { "ActiveOutputs", _digitalOutputs.Count(kv => kv.Value) },
                { "IPAddress", _ipAddress ?? "未知" },
                { "Port", _port }
            }
        };
    }

    private async Task<ActionResult> SendCommandAsync(string command)
    {
        try
        {
            if (_networkStream == null || !_isConnected)
                return ActionResult.Failure("PLC 未連接");

            byte[] data = Encoding.ASCII.GetBytes(command);
            await _networkStream.WriteAsync(data, 0, data.Length);

            byte[] buffer = new byte[1024];
            int bytesRead = await _networkStream.ReadAsync(buffer, 0, buffer.Length);
            string response = Encoding.ASCII.GetString(buffer, 0, bytesRead);

            _logger.LogDebug("PLC 命令: {Command}, 回應: {Response}", command.Trim(), response.Trim());
            
            if (response.Contains("OK") || response.Trim().Length > 0)
            {
                return new ActionResult
                {
                    IsSuccess = true,
                    Message = "命令執行成功",
                    Data = response.Trim()
                };
            }
            
            return ActionResult.Failure($"PLC 回應異常: {response}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "發送 PLC 命令失敗: {Command}", command);
            return ActionResult.Failure($"命令執行失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<int>> ReadEmWordAsync(string emAddress)
    {
        // Keyence PLC 不支持 EM 地址格式
        // 這個方法僅為實現介面，不應在 Keyence PLC 控制器中使用
        _logger.LogWarning("Keyence PLC 不支持 EM 地址格式: {EmAddress}", emAddress);
        return await Task.FromResult(ActionResult<int>.Failure($"Keyence PLC 不支持 EM 地址格式: {emAddress}"));
    }

    public async Task<ActionResult> WriteEmWordAsync(string emAddress, ushort value)
    {
        // Keyence PLC 不支持 EM 地址格式
        // 這個方法僅為實現介面，不應在 Keyence PLC 控制器中使用
        _logger.LogWarning("Keyence PLC 不支持 EM 地址格式: {EmAddress}", emAddress);
        return await Task.FromResult(ActionResult.Failure($"Keyence PLC 不支持 EM 地址格式: {emAddress}"));
    }

    public void Dispose()
    {
        try
        {
            _networkStream?.Close();
            _tcpClient?.Close();
            _tcpClient?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "釋放 PLC 資源失敗");
        }
    }
}