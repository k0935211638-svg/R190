using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

public class DeviceSettingsService : IDeviceSettingsService
{
    private readonly ILogger<DeviceSettingsService> _logger;
    private readonly string _settingsFilePath;
    private DeviceConnectionSettings _epsonSettings;
    private DeviceConnectionSettings _keyenceSettings;
    private SerialConnectionSettings _ioSettings;
    private SerialConnectionSettings _barcodeSettings;

    public DeviceSettingsService(ILogger<DeviceSettingsService> logger)
    {
        _logger = logger;
        _settingsFilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
        
        // 初始化預設設定
        _epsonSettings = new DeviceConnectionSettings
        {
            IPAddress = "192.168.0.100",
            Port = 202,
            ConnectionTimeout = 5000
        };
        
        _keyenceSettings = new DeviceConnectionSettings
        {
            IPAddress = "192.168.1.101",
            Port = 8501,
            ConnectionTimeout = 3000
        };
        
        _ioSettings = new SerialConnectionSettings
        {
            ComPort = "COM3",
            BaudRate = 9600,
            Timeout = 2000
        };

        _barcodeSettings = new SerialConnectionSettings
        {
            ComPort = "COM1",
            BaudRate = 9600,
            Timeout = 3000
        };
    }

    public async Task LoadSettingsAsync()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                var json = await File.ReadAllTextAsync(_settingsFilePath);
                using var document = JsonDocument.Parse(json);
                
                if (document.RootElement.TryGetProperty("DeviceSettings", out var deviceSettings))
                {
                    // 載入 Epson 設定
                    if (deviceSettings.TryGetProperty("EpsonRobot", out var epsonElement))
                    {
                        _epsonSettings.IPAddress = epsonElement.GetProperty("IPAddress").GetString() ?? _epsonSettings.IPAddress;
                        _epsonSettings.Port = epsonElement.GetProperty("Port").GetInt32();
                        _epsonSettings.ConnectionTimeout = epsonElement.GetProperty("ConnectionTimeout").GetInt32();
                    }
                    
                    // 載入 Keyence 設定
                    if (deviceSettings.TryGetProperty("KeyencePLC", out var keyenceElement))
                    {
                        _keyenceSettings.IPAddress = keyenceElement.GetProperty("IPAddress").GetString() ?? _keyenceSettings.IPAddress;
                        _keyenceSettings.Port = keyenceElement.GetProperty("Port").GetInt32();
                        _keyenceSettings.ConnectionTimeout = keyenceElement.GetProperty("ConnectionTimeout").GetInt32();
                    }
                    
                    // 載入 IO 模組設定
                    if (deviceSettings.TryGetProperty("IoModule", out var ioElement))
                    {
                        _ioSettings.ComPort = ioElement.GetProperty("ComPort").GetString() ?? _ioSettings.ComPort;
                        _ioSettings.BaudRate = ioElement.GetProperty("BaudRate").GetInt32();
                        _ioSettings.Timeout = ioElement.GetProperty("Timeout").GetInt32();
                    }

                    // 載入條碼掃描器設定
                    if (deviceSettings.TryGetProperty("BarcodeScanner", out var barcodeElement))
                    {
                        _barcodeSettings.ComPort = barcodeElement.GetProperty("ComPort").GetString() ?? _barcodeSettings.ComPort;
                        _barcodeSettings.BaudRate = barcodeElement.GetProperty("BaudRate").GetInt32();
                        _barcodeSettings.Timeout = barcodeElement.GetProperty("Timeout").GetInt32();
                    }
                }
            }
            
            _logger.LogInformation("設定載入完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "載入設定檔案失敗");
        }
    }

    public Task<DeviceConnectionSettings> GetEpsonRobotSettingsAsync()
    {
        return Task.FromResult(new DeviceConnectionSettings
        {
            IPAddress = _epsonSettings.IPAddress,
            Port = _epsonSettings.Port,
            ConnectionTimeout = _epsonSettings.ConnectionTimeout
        });
    }

    public Task<DeviceConnectionSettings> GetKeyencePlcSettingsAsync()
    {
        return Task.FromResult(new DeviceConnectionSettings
        {
            IPAddress = _keyenceSettings.IPAddress,
            Port = _keyenceSettings.Port,
            ConnectionTimeout = _keyenceSettings.ConnectionTimeout
        });
    }

    public Task<SerialConnectionSettings> GetIoModuleSettingsAsync()
    {
        return Task.FromResult(new SerialConnectionSettings
        {
            ComPort = _ioSettings.ComPort,
            BaudRate = _ioSettings.BaudRate,
            Timeout = _ioSettings.Timeout
        });
    }

    public Task<SerialConnectionSettings> GetBarcodeScannerSettingsAsync()
    {
        return Task.FromResult(new SerialConnectionSettings
        {
            ComPort = _barcodeSettings.ComPort,
            BaudRate = _barcodeSettings.BaudRate,
            Timeout = _barcodeSettings.Timeout
        });
    }

    public Task<ActionResult> UpdateEpsonRobotSettingsAsync(DeviceConnectionSettings settings)
    {
        try
        {
            _epsonSettings.IPAddress = settings.IPAddress;
            _epsonSettings.Port = settings.Port;
            _epsonSettings.ConnectionTimeout = settings.ConnectionTimeout;
            
            _logger.LogInformation("Epson 機械手臂設定已更新: {IP}:{Port}", settings.IPAddress, settings.Port);
            return Task.FromResult(ActionResult.Success("Epson 設定已更新"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "更新 Epson 設定失敗");
            return Task.FromResult(ActionResult.Failure($"更新失敗: {ex.Message}"));
        }
    }

    public Task<ActionResult> UpdateKeyencePlcSettingsAsync(DeviceConnectionSettings settings)
    {
        try
        {
            _keyenceSettings.IPAddress = settings.IPAddress;
            _keyenceSettings.Port = settings.Port;
            _keyenceSettings.ConnectionTimeout = settings.ConnectionTimeout;
            
            _logger.LogInformation("Keyence PLC 設定已更新: {IP}:{Port}", settings.IPAddress, settings.Port);
            return Task.FromResult(ActionResult.Success("Keyence PLC 設定已更新"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "更新 Keyence PLC 設定失敗");
            return Task.FromResult(ActionResult.Failure($"更新失敗: {ex.Message}"));
        }
    }

    public Task<ActionResult> UpdateIoModuleSettingsAsync(SerialConnectionSettings settings)
    {
        try
        {
            _ioSettings.ComPort = settings.ComPort;
            _ioSettings.BaudRate = settings.BaudRate;
            _ioSettings.Timeout = settings.Timeout;

            _logger.LogInformation("IO 模組設定已更新: {ComPort}@{BaudRate}", settings.ComPort, settings.BaudRate);
            return Task.FromResult(ActionResult.Success("IO 模組設定已更新"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "更新 IO 模組設定失敗");
            return Task.FromResult(ActionResult.Failure($"更新失敗: {ex.Message}"));
        }
    }

    public Task<ActionResult> UpdateBarcodeScannerSettingsAsync(SerialConnectionSettings settings)
    {
        try
        {
            _barcodeSettings.ComPort = settings.ComPort;
            _barcodeSettings.BaudRate = settings.BaudRate;
            _barcodeSettings.Timeout = settings.Timeout;

            _logger.LogInformation("條碼掃描器設定已更新: {ComPort}@{BaudRate}", settings.ComPort, settings.BaudRate);
            return Task.FromResult(ActionResult.Success("條碼掃描器設定已更新"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "更新條碼掃描器設定失敗");
            return Task.FromResult(ActionResult.Failure($"更新失敗: {ex.Message}"));
        }
    }

    public async Task<ActionResult> SaveSettingsAsync()
    {
        try
        {
            var settings = new
            {
                Logging = new
                {
                    LogLevel = new
                    {
                        Default = "Information",
                        Microsoft = "Warning",
                        MicrosoftHostingLifetime = "Information"
                    }
                },
                DeviceSettings = new
                {
                    EpsonRobot = new
                    {
                        IPAddress = _epsonSettings.IPAddress,
                        Port = _epsonSettings.Port,
                        ConnectionTimeout = _epsonSettings.ConnectionTimeout
                    },
                    KeyencePLC = new
                    {
                        IPAddress = _keyenceSettings.IPAddress,
                        Port = _keyenceSettings.Port,
                        ConnectionTimeout = _keyenceSettings.ConnectionTimeout
                    },
                    IoModule = new
                    {
                        ComPort = _ioSettings.ComPort,
                        BaudRate = _ioSettings.BaudRate,
                        Timeout = _ioSettings.Timeout
                    },
                    BarcodeScanner = new
                    {
                        ComPort = _barcodeSettings.ComPort,
                        BaudRate = _barcodeSettings.BaudRate,
                        Timeout = _barcodeSettings.Timeout
                    }
                },
                WorkflowSettings = new
                {
                    DefaultTimeout = 30000,
                    MaxRetries = 3,
                    RetryDelay = 1000
                }
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(settings, options);
            await File.WriteAllTextAsync(_settingsFilePath, json);
            
            _logger.LogInformation("設定檔案已保存");
            return ActionResult.Success("設定已保存");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存設定檔案失敗");
            return ActionResult.Failure($"保存失敗: {ex.Message}");
        }
    }
}