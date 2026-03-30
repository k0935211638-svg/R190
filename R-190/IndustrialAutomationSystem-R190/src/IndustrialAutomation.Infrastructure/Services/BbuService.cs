using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

public class BbuService : IBbuService, IDisposable
{
    private readonly ILogger<BbuService> _logger;
    private readonly BbuXlsxReader _xlsxReader;
    private TcpClient? _tcpClient;
    private NetworkStream? _networkStream;
    private bool _isConnected = false;
    private BbuConnectionSetting? _currentConnection;
    private BbuStDeclaration? _currentDeclaration;
    
    public BbuService(ILogger<BbuService> logger, BbuXlsxReader xlsxReader)
    {
        _logger = logger;
        _xlsxReader = xlsxReader;
    }

    public bool IsConnected => _isConnected;

    public async Task<ActionResult<BbuStDeclaration>> LoadBbuDeclarationAsync(string filePath)
    {
        try
        {
            _logger.LogInformation("載入BBU ST宣告文件: {FilePath}", filePath);
            
            var result = await _xlsxReader.ReadBbuDeclarationAsync(filePath);
            
            if (result.IsSuccess)
            {
                _currentDeclaration = result.Data;
                _logger.LogInformation("BBU ST宣告載入成功");
            }
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "載入BBU ST宣告失敗");
            return ActionResult<BbuStDeclaration>.Failure($"載入失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> ConnectToBbuAsync(BbuConnectionSetting connectionSettings)
    {
        try
        {
            _logger.LogInformation("連接到BBU設備: {IpAddress}:{Port}", 
                connectionSettings.IpAddress, connectionSettings.Port);

            if (_isConnected)
            {
                await DisconnectFromBbuAsync();
            }

            _tcpClient = new TcpClient();
            
            if (!int.TryParse(connectionSettings.Port, out int port))
            {
                return ActionResult.Failure($"無效的埠號: {connectionSettings.Port}");
            }

            // 設定連接超時
            _tcpClient.ReceiveTimeout = connectionSettings.Timeout;
            _tcpClient.SendTimeout = connectionSettings.Timeout;
            
            await _tcpClient.ConnectAsync(connectionSettings.IpAddress, port);
            _networkStream = _tcpClient.GetStream();
            
            // 執行握手協議
            var handshakeResult = await PerformHandshakeAsync();
            if (!handshakeResult.IsSuccess)
            {
                await DisconnectFromBbuAsync();
                return handshakeResult;
            }

            _isConnected = true;
            _currentConnection = connectionSettings;
            
            _logger.LogInformation("BBU連接成功");
            return ActionResult.Success("BBU連接成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU連接失敗");
            await DisconnectFromBbuAsync();
            return ActionResult.Failure($"連接失敗: {ex.Message}");
        }
    }

    private async Task<ActionResult> PerformHandshakeAsync()
    {
        try
        {
            _logger.LogInformation("執行BBU握手協議");
            
            // 發送初始握手命令
            var handshakeCommand = "HELLO BBU\r\n";
            var response = await SendCommandAsync(handshakeCommand);
            
            if (!response.IsSuccess)
            {
                return ActionResult.Failure("握手失敗: " + response.Message);
            }

            // 檢查回應
            var responseData = response.Data?.ToString() ?? "";
            if (responseData.Contains("BBU_OK") || responseData.Contains("READY"))
            {
                _logger.LogInformation("BBU握手成功: {Response}", responseData);
                return ActionResult.Success("握手成功");
            }
            else
            {
                return ActionResult.Failure($"握手回應異常: {responseData}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU握手失敗");
            return ActionResult.Failure($"握手失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> DisconnectFromBbuAsync()
    {
        try
        {
            _logger.LogInformation("斷開BBU連接");
            
            if (_networkStream != null)
            {
                // 發送斷開命令
                try
                {
                    await SendCommandAsync("BYE\r\n");
                }
                catch
                {
                    // 忽略斷開時的錯誤
                }
                
                _networkStream.Close();
                _networkStream.Dispose();
                _networkStream = null;
            }
            
            if (_tcpClient != null)
            {
                _tcpClient.Close();
                _tcpClient.Dispose();
                _tcpClient = null;
            }
            
            _isConnected = false;
            _currentConnection = null;
            
            _logger.LogInformation("BBU已斷開連接");
            return ActionResult.Success("BBU已斷開連接");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU斷開連接時發生錯誤");
            return ActionResult.Failure($"斷開連接失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> WriteBbuOutputAsync(string address, object value)
    {
        try
        {
            if (!_isConnected)
            {
                return ActionResult.Failure("BBU未連接");
            }

            _logger.LogInformation("寫入BBU輸出: {Address} = {Value}", address, value);
            
            // 根據不同的數據類型構建命令
            var command = value switch
            {
                bool boolValue => $"WRITE_BOOL {address} {(boolValue ? 1 : 0)}\r\n",
                int intValue => $"WRITE_INT {address} {intValue}\r\n",
                double doubleValue => $"WRITE_REAL {address} {doubleValue:F3}\r\n",
                string stringValue => $"WRITE_STRING {address} {stringValue}\r\n",
                _ => $"WRITE {address} {value}\r\n"
            };
            
            var result = await SendCommandAsync(command);
            
            if (result.IsSuccess)
            {
                _logger.LogInformation("BBU輸出寫入成功");
                return ActionResult.Success($"輸出 {address} 寫入成功");
            }
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU輸出寫入失敗");
            return ActionResult.Failure($"寫入失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<object>> ReadBbuInputAsync(string address)
    {
        try
        {
            if (!_isConnected)
            {
                return ActionResult<object>.Failure("BBU未連接");
            }

            _logger.LogInformation("讀取BBU輸入: {Address}", address);
            
            var command = $"READ {address}\r\n";
            var result = await SendCommandAsync(command);
            
            if (result.IsSuccess)
            {
                var responseData = result.Data?.ToString()?.Trim() ?? "";
                var parsedValue = ParseResponseValue(responseData);
                
                _logger.LogInformation("BBU輸入讀取成功: {Address} = {Value}", address, parsedValue);
                return ActionResult<object>.Success(parsedValue);
            }
            
            return ActionResult<object>.Failure(result.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU輸入讀取失敗");
            return ActionResult<object>.Failure($"讀取失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SynchronizeIoMappingsAsync(BbuWorksheetData worksheetData)
    {
        try
        {
            if (!_isConnected)
            {
                return ActionResult.Failure("BBU未連接");
            }

            _logger.LogInformation("同步BBU IO映射，工作表: {WorksheetName}", worksheetData.Name);
            
            var successCount = 0;
            var errorCount = 0;
            
            // 同步輸入映射
            foreach (var ioMapping in worksheetData.IoMappings)
            {
                if (!string.IsNullOrEmpty(ioMapping.InputAddress))
                {
                    var readResult = await ReadBbuInputAsync(ioMapping.InputAddress);
                    if (readResult.IsSuccess)
                    {
                        successCount++;
                        _logger.LogDebug("讀取輸入成功: {Address} = {Value}", 
                            ioMapping.InputAddress, readResult.Data);
                    }
                    else
                    {
                        errorCount++;
                        _logger.LogWarning("讀取輸入失敗: {Address}, 錯誤: {Error}", 
                            ioMapping.InputAddress, readResult.Message);
                    }
                }
                
                // 對於輸出映射，可以設定預設值
                if (!string.IsNullOrEmpty(ioMapping.OutputAddress))
                {
                    var writeResult = await WriteBbuOutputAsync(ioMapping.OutputAddress, false);
                    if (writeResult.IsSuccess)
                    {
                        successCount++;
                    }
                    else
                    {
                        errorCount++;
                        _logger.LogWarning("寫入輸出失敗: {Address}, 錯誤: {Error}", 
                            ioMapping.OutputAddress, writeResult.Message);
                    }
                }
            }
            
            _logger.LogInformation("BBU IO映射同步完成，成功: {SuccessCount}，失敗: {ErrorCount}", 
                successCount, errorCount);
            
            if (errorCount == 0)
            {
                return ActionResult.Success($"IO映射同步成功，處理 {successCount} 個映射");
            }
            else
            {
                return ActionResult.Success($"IO映射同步完成，成功: {successCount}，失敗: {errorCount}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU IO映射同步失敗");
            return ActionResult.Failure($"同步失敗: {ex.Message}");
        }
    }

    private async Task<ActionResult> SendCommandAsync(string command)
    {
        try
        {
            if (_networkStream == null || !_isConnected)
            {
                return ActionResult.Failure("BBU未連接");
            }

            var commandBytes = Encoding.UTF8.GetBytes(command);
            await _networkStream.WriteAsync(commandBytes, 0, commandBytes.Length);
            
            // 讀取回應
            var buffer = new byte[1024];
            var bytesRead = await _networkStream.ReadAsync(buffer, 0, buffer.Length);
            var response = Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
            
            _logger.LogDebug("BBU命令: {Command}, 回應: {Response}", command.Trim(), response);
            
            if (response.Contains("OK") || response.Contains("SUCCESS"))
            {
                return new ActionResult
                {
                    IsSuccess = true,
                    Message = "命令執行成功",
                    Data = response
                };
            }
            else if (response.Contains("ERROR") || response.Contains("FAIL"))
            {
                return ActionResult.Failure($"BBU回應錯誤: {response}");
            }
            
            return new ActionResult
            {
                IsSuccess = true,
                Message = "命令執行完成",
                Data = response
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BBU命令發送失敗: {Command}", command);
            return ActionResult.Failure($"命令執行失敗: {ex.Message}");
        }
    }

    private object ParseResponseValue(string responseData)
    {
        // 嘗試解析不同類型的數據
        if (bool.TryParse(responseData, out bool boolValue))
        {
            return boolValue;
        }
        
        if (responseData == "0" || responseData == "1")
        {
            return responseData == "1";
        }
        
        if (int.TryParse(responseData, out int intValue))
        {
            return intValue;
        }
        
        if (double.TryParse(responseData, out double doubleValue))
        {
            return doubleValue;
        }
        
        return responseData;
    }

    public void Dispose()
    {
        DisconnectFromBbuAsync().GetAwaiter().GetResult();
        _xlsxReader?.Dispose();
    }
}