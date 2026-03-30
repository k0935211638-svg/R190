using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Controllers;

public class IoHelper : IIoHelper
{
    private readonly ILogger<IoHelper> _logger;
    private readonly Dictionary<int, string> _rfidData = new();
    private readonly Dictionary<int, bool> _sensors = new();
    private readonly Dictionary<int, bool> _outputs = new();
    private bool _isConnected = false;

    public IoHelper(ILogger<IoHelper> logger)
    {
        _logger = logger;
        InitializeIOMap();
    }

    public bool IsConnected => _isConnected;

    private void InitializeIOMap()
    {
        for (int i = 0; i < 16; i++)
        {
            _rfidData[i] = string.Empty;
            _sensors[i] = false;
            _outputs[i] = false;
        }
    }

    public async Task<ActionResult> ConnectAsync()
    {
        try
        {
            _logger.LogInformation("開始連接 IO 模組");
            
            await Task.Delay(800);
            
            _isConnected = true;
            _logger.LogInformation("IO 模組連接成功");
            
            return ActionResult.Success("IO 模組連接成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "IO 模組連接失敗");
            return ActionResult.Failure($"IO 模組連接失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("斷開 IO 模組連接");
            
            await Task.Delay(300);
            
            _isConnected = false;
            _logger.LogInformation("IO 模組已斷開");
            
            return ActionResult.Success("IO 模組已斷開");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開 IO 模組失敗");
            return ActionResult.Failure($"斷開失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<string>> ReadRFIDAsync(int port)
    {
        try
        {
            if (!_isConnected)
                return ActionResult<string>.Failure("IO 模組未連接");

            _logger.LogInformation("讀取 RFID Port {Port}", port);
            
            await Task.Delay(500);
            
            var data = _rfidData.GetValueOrDefault(port, $"RFID_DATA_{port}_{DateTime.Now:HHmmss}");
            _rfidData[port] = data;
            
            _logger.LogInformation("RFID 讀取成功: {Data}", data);
            
            return ActionResult<string>.Success(data, $"RFID Port {port} 讀取成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RFID 讀取失敗");
            return ActionResult<string>.Failure($"RFID Port {port} 讀取失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> WriteRFIDAsync(int port, string data)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("IO 模組未連接");

            _logger.LogInformation("寫入 RFID Port {Port}: {Data}", port, data);
            
            await Task.Delay(800);
            
            _rfidData[port] = data;
            
            _logger.LogInformation("RFID 寫入成功");
            
            return ActionResult.Success($"RFID Port {port} 寫入成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "RFID 寫入失敗");
            return ActionResult.Failure($"RFID Port {port} 寫入失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<bool>> ReadSensorAsync(int port)
    {
        try
        {
            if (!_isConnected)
                return ActionResult<bool>.Failure("IO 模組未連接");

            await Task.Delay(100);
            
            var sensorValue = _sensors.GetValueOrDefault(port, Random.Shared.Next(0, 2) == 1);
            _sensors[port] = sensorValue;
            
            _logger.LogDebug("感測器 Port {Port}: {Value}", port, sensorValue);
            
            return ActionResult<bool>.Success(sensorValue, $"感測器 Port {port}: {sensorValue}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "感測器讀取失敗");
            return ActionResult<bool>.Failure($"感測器 Port {port} 讀取失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SetOutputAsync(int port, bool value)
    {
        try
        {
            if (!_isConnected)
                return ActionResult.Failure("IO 模組未連接");

            _logger.LogInformation("設定輸出 Port {Port}: {Value}", port, value);
            
            _outputs[port] = value;
            await Task.Delay(50);
            
            return ActionResult.Success($"輸出 Port {port} 設為 {value}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設定輸出失敗");
            return ActionResult.Failure($"設定輸出 Port {port} 失敗: {ex.Message}");
        }
    }

    public async Task<DeviceStatus> GetStatusAsync()
    {
        await Task.Delay(50);
        
        return new DeviceStatus
        {
            DeviceName = "IO Module",
            DeviceType = DeviceType.IOModule,
            IsConnected = _isConnected,
            IsReady = _isConnected,
            HasError = false,
            ErrorMessage = string.Empty,
            LastUpdateTime = DateTime.Now,
            Properties = new Dictionary<string, object>
            {
                { "ActiveSensors", _sensors.Count(kv => kv.Value) },
                { "ActiveOutputs", _outputs.Count(kv => kv.Value) },
                { "RFIDPorts", _rfidData.Count(kv => !string.IsNullOrEmpty(kv.Value)) }
            }
        };
    }
}