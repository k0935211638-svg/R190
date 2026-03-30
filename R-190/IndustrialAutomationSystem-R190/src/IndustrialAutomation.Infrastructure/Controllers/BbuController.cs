using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Controllers;

public class BbuController : IDisposable
{
    private readonly ILogger<BbuController> _logger;
    private readonly IBbuService _bbuService;
    private BbuStDeclaration? _currentDeclaration;
    private bool _isInitialized = false;

    public BbuController(ILogger<BbuController> logger, IBbuService bbuService)
    {
        _logger = logger;
        _bbuService = bbuService;
    }

    public bool IsConnected => _bbuService.IsConnected;
    public bool IsInitialized => _isInitialized;

    public async Task<ActionResult> InitializeAsync(string xlsxFilePath)
    {
        try
        {
            _logger.LogInformation("初始化BBU控制器，載入配置文件: {FilePath}", xlsxFilePath);

            // 載入BBU ST宣告
            var loadResult = await _bbuService.LoadBbuDeclarationAsync(xlsxFilePath);
            if (!loadResult.IsSuccess)
            {
                return ActionResult.Failure($"載入BBU配置失敗: {loadResult.Message}");
            }

            _currentDeclaration = loadResult.Data;
            
            // 嘗試自動連接到BBU設備（如果有連接設定）
            var autoConnectResult = await TryAutoConnectAsync();
            if (!autoConnectResult.IsSuccess)
            {
                _logger.LogWarning("自動連接BBU失敗: {Message}", autoConnectResult.Message);
            }

            _isInitialized = true;
            _logger.LogInformation("BBU控制器初始化完成");
            
            return ActionResult.Success("BBU控制器初始化完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU控制器初始化失敗");
            return ActionResult.Failure($"初始化失敗: {ex.Message}");
        }
    }

    private async Task<ActionResult> TryAutoConnectAsync()
    {
        if (_currentDeclaration == null)
        {
            return ActionResult.Failure("未載入BBU宣告");
        }

        // 查找連接設定
        BbuConnectionSetting? connectionSetting = null;
        
        foreach (var worksheet in _currentDeclaration.Worksheets.Values)
        {
            var setting = worksheet.ConnectionSettings.FirstOrDefault();
            if (setting != null && !string.IsNullOrEmpty(setting.IpAddress))
            {
                connectionSetting = setting;
                break;
            }
        }

        if (connectionSetting == null)
        {
            return ActionResult.Failure("未找到有效的連接設定");
        }

        return await _bbuService.ConnectToBbuAsync(connectionSetting);
    }

    public async Task<ActionResult> ConnectAsync(string ipAddress, int port, string protocol = "TCP")
    {
        try
        {
            var connectionSetting = new BbuConnectionSetting
            {
                Name = "Manual Connection",
                IpAddress = ipAddress,
                Port = port.ToString(),
                Protocol = protocol,
                Timeout = 5000,
                RetryCount = 3
            };

            return await _bbuService.ConnectToBbuAsync(connectionSetting);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU手動連接失敗");
            return ActionResult.Failure($"連接失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> DisconnectAsync()
    {
        return await _bbuService.DisconnectFromBbuAsync();
    }

    public async Task<ActionResult> WriteDigitalOutputAsync(string address, bool value)
    {
        if (!_isInitialized)
        {
            return ActionResult.Failure("BBU控制器未初始化");
        }

        return await _bbuService.WriteBbuOutputAsync(address, value);
    }

    public async Task<ActionResult<bool>> ReadDigitalInputAsync(string address)
    {
        if (!_isInitialized)
        {
            return ActionResult<bool>.Failure("BBU控制器未初始化");
        }

        var result = await _bbuService.ReadBbuInputAsync(address);
        if (result.IsSuccess)
        {
            if (result.Data is bool boolValue)
            {
                return ActionResult<bool>.Success(boolValue);
            }
            else if (result.Data != null)
            {
                // 嘗試轉換其他類型到布林值
                var stringValue = result.Data.ToString();
                if (bool.TryParse(stringValue, out bool parsedBool))
                {
                    return ActionResult<bool>.Success(parsedBool);
                }
                else if (stringValue == "1" || stringValue?.ToLower() == "true")
                {
                    return ActionResult<bool>.Success(true);
                }
                else if (stringValue == "0" || stringValue?.ToLower() == "false")
                {
                    return ActionResult<bool>.Success(false);
                }
            }
        }

        return ActionResult<bool>.Failure(result.Message);
    }

    public async Task<ActionResult> WriteAnalogOutputAsync(string address, double value)
    {
        if (!_isInitialized)
        {
            return ActionResult.Failure("BBU控制器未初始化");
        }

        return await _bbuService.WriteBbuOutputAsync(address, value);
    }

    public async Task<ActionResult<double>> ReadAnalogInputAsync(string address)
    {
        if (!_isInitialized)
        {
            return ActionResult<double>.Failure("BBU控制器未初始化");
        }

        var result = await _bbuService.ReadBbuInputAsync(address);
        if (result.IsSuccess)
        {
            if (result.Data is double doubleValue)
            {
                return ActionResult<double>.Success(doubleValue);
            }
            else if (result.Data != null && double.TryParse(result.Data.ToString(), out double parsedDouble))
            {
                return ActionResult<double>.Success(parsedDouble);
            }
        }

        return ActionResult<double>.Failure(result.Message);
    }

    public async Task<ActionResult> SynchronizeAllIoMappingsAsync()
    {
        if (!_isInitialized || _currentDeclaration == null)
        {
            return ActionResult.Failure("BBU控制器未初始化");
        }

        _logger.LogInformation("開始同步所有BBU IO映射");

        var totalSuccess = 0;
        var totalErrors = 0;

        foreach (var worksheet in _currentDeclaration.Worksheets.Values)
        {
            if (worksheet.IoMappings.Any())
            {
                var result = await _bbuService.SynchronizeIoMappingsAsync(worksheet);
                if (result.IsSuccess)
                {
                    totalSuccess++;
                }
                else
                {
                    totalErrors++;
                    _logger.LogWarning("工作表 {WorksheetName} IO映射同步失敗: {Message}", 
                        worksheet.Name, result.Message);
                }
            }
        }

        var message = $"IO映射同步完成，成功: {totalSuccess}，失敗: {totalErrors}";
        _logger.LogInformation(message);

        return ActionResult.Success(message);
    }

    public async Task<DeviceStatus> GetBbuStatusAsync()
    {
        await Task.Delay(50); // 模擬狀態檢查時間

        return new DeviceStatus
        {
            DeviceName = "BBU Controller",
            DeviceType = DeviceType.BBU,
            IsConnected = _bbuService.IsConnected,
            IsReady = _isInitialized && _bbuService.IsConnected,
            HasError = false,
            ErrorMessage = string.Empty,
            LastUpdateTime = DateTime.Now,
            Properties = new Dictionary<string, object>
            {
                { "Initialized", _isInitialized },
                { "ConfigLoaded", _currentDeclaration != null },
                { "WorksheetCount", _currentDeclaration?.Worksheets.Count ?? 0 },
                { "TotalVariables", _currentDeclaration?.Worksheets.Values.Sum(w => w.Variables.Count) ?? 0 },
                { "TotalIoMappings", _currentDeclaration?.Worksheets.Values.Sum(w => w.IoMappings.Count) ?? 0 }
            }
        };
    }

    public BbuStDeclaration? GetCurrentDeclaration()
    {
        return _currentDeclaration;
    }

    public static async Task<ActionResult> ValidateBbuXlsxFileAsync(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
            {
                return ActionResult.Failure($"文件不存在: {filePath}");
            }

            var fileInfo = new FileInfo(filePath);
            if (fileInfo.Extension.ToLower() != ".xlsx")
            {
                return ActionResult.Failure("文件必須是XLSX格式");
            }

            if (fileInfo.Length == 0)
            {
                return ActionResult.Failure("文件是空的");
            }

            // 可以添加更多驗證邏輯
            return ActionResult.Success("文件驗證通過");
        }
        catch (Exception ex)
        {
            return ActionResult.Failure($"文件驗證失敗: {ex.Message}");
        }
    }

    public void Dispose()
    {
        try
        {
            _bbuService?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "釋放BBU控制器資源失敗");
        }
    }
}