using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;
using OfficeOpenXml;

namespace IndustrialAutomation.Infrastructure.Services;

public class BbuXlsxReader : IDisposable
{
    private readonly ILogger<BbuXlsxReader> _logger;
    
    public BbuXlsxReader(ILogger<BbuXlsxReader> logger)
    {
        _logger = logger;
        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
    }

    public async Task<ActionResult<BbuStDeclaration>> ReadBbuDeclarationAsync(string filePath)
    {
        try
        {
            _logger.LogInformation("開始讀取BBU ST宣告文件: {FilePath}", filePath);

            if (!File.Exists(filePath))
            {
                return ActionResult<BbuStDeclaration>.Failure($"文件不存在: {filePath}");
            }

            using var package = new ExcelPackage(new FileInfo(filePath));
            var bbuDeclaration = new BbuStDeclaration();

            // 讀取工作表
            foreach (var worksheet in package.Workbook.Worksheets)
            {
                _logger.LogInformation("處理工作表: {WorksheetName}", worksheet.Name);
                
                var sheetData = await ProcessWorksheetAsync(worksheet);
                bbuDeclaration.Worksheets.Add(worksheet.Name, sheetData);
            }

            _logger.LogInformation("BBU ST宣告文件讀取完成，共處理 {Count} 個工作表", bbuDeclaration.Worksheets.Count);
            
            return ActionResult<BbuStDeclaration>.Success(bbuDeclaration);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取BBU ST宣告文件失敗");
            return ActionResult<BbuStDeclaration>.Failure($"讀取文件失敗: {ex.Message}");
        }
    }

    private async Task<BbuWorksheetData> ProcessWorksheetAsync(ExcelWorksheet worksheet)
    {
        var worksheetData = new BbuWorksheetData
        {
            Name = worksheet.Name,
            Variables = new List<BbuVariable>(),
            IoMappings = new List<BbuIoMapping>(),
            ConnectionSettings = new List<BbuConnectionSetting>()
        };

        // 獲取工作表範圍
        var range = worksheet.Dimension;
        if (range == null)
        {
            _logger.LogWarning("工作表 {WorksheetName} 沒有數據", worksheet.Name);
            return worksheetData;
        }

        _logger.LogInformation("工作表 {WorksheetName} 範圍: {StartRow}-{EndRow}, {StartCol}-{EndCol}", 
            worksheet.Name, range.Start.Row, range.End.Row, range.Start.Column, range.End.Column);

        // 讀取標題行以確定欄位結構
        var headers = new Dictionary<int, string>();
        for (int col = range.Start.Column; col <= range.End.Column; col++)
        {
            var headerValue = worksheet.Cells[1, col].Value?.ToString()?.Trim();
            if (!string.IsNullOrEmpty(headerValue))
            {
                headers[col] = headerValue;
            }
        }

        // 處理數據行
        for (int row = 2; row <= range.End.Row; row++)
        {
            var rowData = new Dictionary<string, string>();
            bool hasData = false;

            // 讀取該行的所有欄位
            for (int col = range.Start.Column; col <= range.End.Column; col++)
            {
                var cellValue = worksheet.Cells[row, col].Value?.ToString()?.Trim();
                if (!string.IsNullOrEmpty(cellValue))
                {
                    hasData = true;
                    if (headers.ContainsKey(col))
                    {
                        rowData[headers[col]] = cellValue;
                    }
                }
            }

            if (hasData)
            {
                await ProcessRowDataAsync(rowData, worksheetData);
            }
        }

        _logger.LogInformation("工作表 {WorksheetName} 處理完成: 變數{VarCount}個, IO映射{IoCount}個, 連接設定{ConnCount}個", 
            worksheet.Name, worksheetData.Variables.Count, worksheetData.IoMappings.Count, worksheetData.ConnectionSettings.Count);

        return worksheetData;
    }

    private async Task ProcessRowDataAsync(Dictionary<string, string> rowData, BbuWorksheetData worksheetData)
    {
        await Task.Delay(1); // 保持異步性質

        // 判斷數據類型並處理
        if (IsVariableDeclaration(rowData))
        {
            var variable = ParseVariableDeclaration(rowData);
            if (variable != null)
            {
                worksheetData.Variables.Add(variable);
            }
        }
        else if (IsIoMapping(rowData))
        {
            var ioMapping = ParseIoMapping(rowData);
            if (ioMapping != null)
            {
                worksheetData.IoMappings.Add(ioMapping);
            }
        }
        else if (IsConnectionSetting(rowData))
        {
            var connectionSetting = ParseConnectionSetting(rowData);
            if (connectionSetting != null)
            {
                worksheetData.ConnectionSettings.Add(connectionSetting);
            }
        }
    }

    private bool IsVariableDeclaration(Dictionary<string, string> rowData)
    {
        // 檢查是否為變數宣告，通常包含變數名、類型等欄位
        return rowData.ContainsKey("變數名") || rowData.ContainsKey("Variable") || 
               rowData.ContainsKey("Name") || rowData.ContainsKey("變數型態") ||
               rowData.ContainsKey("Type");
    }

    private bool IsIoMapping(Dictionary<string, string> rowData)
    {
        // 檢查是否為IO映射，通常包含輸入/輸出地址
        return rowData.ContainsKey("輸入地址") || rowData.ContainsKey("輸出地址") ||
               rowData.ContainsKey("Input") || rowData.ContainsKey("Output") ||
               rowData.ContainsKey("I/O");
    }

    private bool IsConnectionSetting(Dictionary<string, string> rowData)
    {
        // 檢查是否為連接設定，通常包含IP、Port等
        return rowData.ContainsKey("IP") || rowData.ContainsKey("Port") ||
               rowData.ContainsKey("連接設定") || rowData.ContainsKey("Connection");
    }

    private BbuVariable? ParseVariableDeclaration(Dictionary<string, string> rowData)
    {
        try
        {
            var variable = new BbuVariable();
            
            // 解析變數名稱
            variable.Name = GetValue(rowData, new[] { "變數名", "Variable", "Name" });
            
            // 解析變數類型
            variable.Type = GetValue(rowData, new[] { "變數型態", "Type", "DataType" });
            
            // 解析初始值
            variable.InitialValue = GetValue(rowData, new[] { "初始值", "Initial", "Default" });
            
            // 解析描述
            variable.Description = GetValue(rowData, new[] { "描述", "Description", "Comment" });

            // 解析地址
            variable.Address = GetValue(rowData, new[] { "地址", "Address", "Addr" });

            if (string.IsNullOrEmpty(variable.Name))
            {
                return null;
            }

            return variable;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "解析變數宣告失敗");
            return null;
        }
    }

    private BbuIoMapping? ParseIoMapping(Dictionary<string, string> rowData)
    {
        try
        {
            var ioMapping = new BbuIoMapping();
            
            ioMapping.Name = GetValue(rowData, new[] { "名稱", "Name" });
            ioMapping.InputAddress = GetValue(rowData, new[] { "輸入地址", "Input", "InputAddr" });
            ioMapping.OutputAddress = GetValue(rowData, new[] { "輸出地址", "Output", "OutputAddr" });
            ioMapping.Description = GetValue(rowData, new[] { "描述", "Description" });

            if (string.IsNullOrEmpty(ioMapping.InputAddress) && string.IsNullOrEmpty(ioMapping.OutputAddress))
            {
                return null;
            }

            return ioMapping;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "解析IO映射失敗");
            return null;
        }
    }

    private BbuConnectionSetting? ParseConnectionSetting(Dictionary<string, string> rowData)
    {
        try
        {
            var connectionSetting = new BbuConnectionSetting();
            
            connectionSetting.Name = GetValue(rowData, new[] { "名稱", "Name" });
            connectionSetting.IpAddress = GetValue(rowData, new[] { "IP", "IpAddress", "IP地址" });
            connectionSetting.Port = GetValue(rowData, new[] { "Port", "埠號" });
            connectionSetting.Protocol = GetValue(rowData, new[] { "Protocol", "協議", "通訊協議" });
            connectionSetting.Description = GetValue(rowData, new[] { "描述", "Description" });

            if (string.IsNullOrEmpty(connectionSetting.IpAddress) && string.IsNullOrEmpty(connectionSetting.Port))
            {
                return null;
            }

            return connectionSetting;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "解析連接設定失敗");
            return null;
        }
    }

    private string GetValue(Dictionary<string, string> rowData, string[] possibleKeys)
    {
        foreach (var key in possibleKeys)
        {
            if (rowData.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
            {
                return value;
            }
        }
        return string.Empty;
    }

    public void Dispose()
    {
        // 清理資源
    }
}