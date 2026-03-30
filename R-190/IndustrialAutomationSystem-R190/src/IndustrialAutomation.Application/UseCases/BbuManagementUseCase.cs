using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.UseCases;

public class BbuManagementUseCase
{
    private readonly ILogger<BbuManagementUseCase> _logger;
    private readonly IBbuService _bbuService;

    public BbuManagementUseCase(ILogger<BbuManagementUseCase> logger, IBbuService bbuService)
    {
        _logger = logger;
        _bbuService = bbuService;
    }

    public async Task<ActionResult> InitializeBbuFromXlsxAsync(string xlsxFilePath)
    {
        try
        {
            _logger.LogInformation("開始初始化BBU系統，配置文件: {FilePath}", xlsxFilePath);

            // 驗證文件
            var validationResult = ValidateBbuXlsxFile(xlsxFilePath);
            if (!validationResult.IsSuccess)
            {
                return validationResult;
            }

            // 載入BBU ST宣告
            var loadResult = await _bbuService.LoadBbuDeclarationAsync(xlsxFilePath);
            if (!loadResult.IsSuccess)
            {
                return loadResult;
            }

            _logger.LogInformation("BBU系統初始化完成");
            return ActionResult.Success("BBU系統初始化完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU系統初始化失敗");
            return ActionResult.Failure($"初始化失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> ConnectToBbuAsync(BbuConnectionSetting connectionSettings)
    {
        try
        {
            _logger.LogInformation("嘗試連接BBU設備: {IpAddress}:{Port}", 
                connectionSettings.IpAddress, connectionSettings.Port);

            var connectResult = await _bbuService.ConnectToBbuAsync(connectionSettings);
            if (!connectResult.IsSuccess)
            {
                return connectResult;
            }

            _logger.LogInformation("BBU連接成功");
            return ActionResult.Success("BBU連接成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU連接失敗");
            return ActionResult.Failure($"連接失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> DisconnectFromBbuAsync()
    {
        return await _bbuService.DisconnectFromBbuAsync();
    }

    public async Task<ActionResult> PerformBbuDigitalOutputTestAsync(string address, bool value, int durationMs = 1000)
    {
        try
        {
            _logger.LogInformation("執行BBU數位輸出測試: {Address} = {Value}, 持續時間: {Duration}ms", 
                address, value, durationMs);

            if (!_bbuService.IsConnected)
            {
                return ActionResult.Failure("BBU未連接");
            }

            // 設置輸出值
            var writeResult = await _bbuService.WriteBbuOutputAsync(address, value);
            if (!writeResult.IsSuccess)
            {
                return writeResult;
            }

            // 等待指定時間
            if (durationMs > 0)
            {
                await Task.Delay(durationMs);

                // 恢復預設狀態（通常是關閉）
                var resetResult = await _bbuService.WriteBbuOutputAsync(address, false);
                if (!resetResult.IsSuccess)
                {
                    _logger.LogWarning("恢復預設狀態失敗: {Message}", resetResult.Message);
                }
            }

            return ActionResult.Success($"BBU數位輸出測試完成: {address}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU數位輸出測試失敗");
            return ActionResult.Failure($"測試失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<object>> ReadBbuValueAsync(string address)
    {
        try
        {
            if (!_bbuService.IsConnected)
            {
                return ActionResult<object>.Failure("BBU未連接");
            }

            return await _bbuService.ReadBbuInputAsync(address);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取BBU值失敗");
            return ActionResult<object>.Failure($"讀取失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> WriteBbuValueAsync(string address, object value)
    {
        try
        {
            if (!_bbuService.IsConnected)
            {
                return ActionResult.Failure("BBU未連接");
            }

            return await _bbuService.WriteBbuOutputAsync(address, value);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "寫入BBU值失敗");
            return ActionResult.Failure($"寫入失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> ValidateAndLoadDefaultBbuConfigAsync()
    {
        try
        {
            // 查找預設的BBU配置文件
            var defaultXlsxPath = Path.Combine(Directory.GetCurrentDirectory(), "BBU", "ST宣告_有利康_BBU_20250729 的複本 的複本.xlsx");
            
            if (!File.Exists(defaultXlsxPath))
            {
                return ActionResult.Failure($"找不到預設BBU配置文件: {defaultXlsxPath}");
            }

            _logger.LogInformation("載入預設BBU配置文件: {Path}", defaultXlsxPath);
            return await InitializeBbuFromXlsxAsync(defaultXlsxPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "載入預設BBU配置失敗");
            return ActionResult.Failure($"載入預設配置失敗: {ex.Message}");
        }
    }

    public bool IsConnected => _bbuService.IsConnected;

    private ActionResult ValidateBbuXlsxFile(string filePath)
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

            return ActionResult.Success("文件驗證通過");
        }
        catch (Exception ex)
        {
            return ActionResult.Failure($"文件驗證失敗: {ex.Message}");
        }
    }
}