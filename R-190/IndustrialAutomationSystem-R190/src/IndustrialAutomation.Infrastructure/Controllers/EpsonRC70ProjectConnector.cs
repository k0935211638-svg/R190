using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using IndustrialAutomation.Domain.ValueObjects;

namespace IndustrialAutomation.Infrastructure.Controllers;

public class EpsonRC70ProjectConnector : IDisposable
{
    private readonly ILogger<EpsonRC70ProjectConnector> _logger;
    private TcpClient? _tcpClient;
    private NetworkStream? _networkStream;
    private bool _isConnected = false;
    private string _projectPath = string.Empty;
    private string _serverIP = "192.168.0.100";
    private int _mainPort = 202;
    private int _ioPort = 203;
    private int _emergencyPort = 205;

    public EpsonRC70ProjectConnector(ILogger<EpsonRC70ProjectConnector> logger)
    {
        _logger = logger;
    }

    public bool IsConnected => _isConnected;
    public string ProjectPath => _projectPath;

    public async Task<ActionResult> ConnectToProjectAsync(string projectPath, string serverIP = "192.168.0.100")
    {
        try
        {
            _projectPath = projectPath;
            _serverIP = serverIP;
            
            _logger.LogInformation("嘗試連接到 Epson RC70 項目: {ProjectPath}, 服務器IP: {ServerIP}", projectPath, serverIP);
            
            if (!Directory.Exists(projectPath))
            {
                return ActionResult.Failure($"項目路徑不存在: {projectPath}");
            }

            var sprjFile = Path.Combine(projectPath, Path.GetFileName(projectPath) + ".sprj");
            if (!File.Exists(sprjFile))
            {
                return ActionResult.Failure($"找不到項目文件: {sprjFile}");
            }

            await ConnectToMainPortAsync();
            
            _isConnected = true;
            _logger.LogInformation("成功連接到 Epson RC70 項目");
            
            return ActionResult.Success("成功連接到 Epson RC70 項目");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接到 Epson RC70 項目失敗");
            return ActionResult.Failure($"連接失敗: {ex.Message}");
        }
    }

    private async Task ConnectToMainPortAsync()
    {
        _tcpClient = new TcpClient();
        await _tcpClient.ConnectAsync(IPAddress.Parse(_serverIP), _mainPort);
        _networkStream = _tcpClient.GetStream();
        
        var welcomeMessage = await ReadResponseAsync();
        _logger.LogInformation("收到歡迎消息: {Message}", welcomeMessage);
    }

    public async Task<ActionResult> SendRobotCommandAsync(string command, params string[] parameters)
    {
        try
        {
            if (!_isConnected || _networkStream == null)
            {
                return ActionResult.Failure("未連接到 RC70 項目");
            }

            var commandString = string.Join(",", new[] { command }.Concat(parameters));
            _logger.LogInformation("發送命令: {Command}", commandString);
            
            var commandBytes = Encoding.UTF8.GetBytes(commandString + "\r\n");
            await _networkStream.WriteAsync(commandBytes, 0, commandBytes.Length);
            
            var response = await ReadResponseAsync();
            _logger.LogInformation("收到回應: {Response}", response);
            
            if (response.Contains("_ok"))
            {
                return ActionResult.Success($"命令執行成功: {response}");
            }
            else if (response.Contains("_err"))
            {
                return ActionResult.Failure($"命令執行錯誤: {response}");
            }
            
            return ActionResult.Success(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "發送機器人命令失敗");
            return ActionResult.Failure($"命令失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> MoveToPositionAsync(double x, double y, double z, int mode = 0, int safeMode = 3, string handMode = "L")
    {
        try
        {
            var result = await SendRobotCommandAsync("robotaction", 
                mode.ToString(), 
                safeMode.ToString(), 
                x.ToString("F3"), 
                y.ToString("F3"), 
                z.ToString("F3"), 
                z.ToString("F3"),
                handMode);
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動到指定位置失敗");
            return ActionResult.Failure($"移動失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<string>> GetCurrentPositionAsync()
    {
        try
        {
            var result = await SendRobotCommandAsync("readposition");
            if (result.IsSuccess)
            {
                return ActionResult<string>.Success(result.Message);
            }
            return ActionResult<string>.Failure(result.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "獲取當前位置失敗");
            return ActionResult<string>.Failure($"獲取位置失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<string>> GetJointAnglesAsync()
    {
        try
        {
            var result = await SendRobotCommandAsync("rjoint");
            if (result.IsSuccess)
            {
                return ActionResult<string>.Success(result.Message);
            }
            return ActionResult<string>.Failure(result.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "獲取關節角度失敗");
            return ActionResult<string>.Failure($"獲取關節角度失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SetSpeedAsync(int speedPercent)
    {
        try
        {
            var result = await SendRobotCommandAsync("spd", speedPercent.ToString());
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設置速度失敗");
            return ActionResult.Failure($"設置速度失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> GetScrewAsync(double x, double y, double z)
    {
        try
        {
            var result = await SendRobotCommandAsync("getscrew", "0", "0", 
                x.ToString("F3"), 
                y.ToString("F3"), 
                z.ToString("F3"), 
                z.ToString("F3"), 
                "L");
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "取螺絲失敗");
            return ActionResult.Failure($"取螺絲失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> GoToSafeZAsync(double safeZ)
    {
        try
        {
            var result = await SendRobotCommandAsync("safez", "0", "0", "0", "0", "0", safeZ.ToString("F3"));
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動到安全高度失敗");
            return ActionResult.Failure($"移動到安全高度失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> SetOutputAsync(int outputNumber, bool state)
    {
        try
        {
            var result = await SendRobotCommandAsync("msetout", 
                state ? "1" : "0", 
                outputNumber.ToString());
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設置輸出失敗");
            return ActionResult.Failure($"設置輸出失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult<string>> RequestIOStatusAsync()
    {
        try
        {
            var result = await SendRobotCommandAsync("requestio");
            if (result.IsSuccess)
            {
                return ActionResult<string>.Success(result.Message);
            }
            return ActionResult<string>.Failure(result.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "請求IO狀態失敗");
            return ActionResult<string>.Failure($"請求IO狀態失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> ConfigureIOMapAsync(int inputOutput, int ioIndex, int mappedValue)
    {
        try
        {
            var result = await SendRobotCommandAsync("iomap", 
                inputOutput.ToString(), 
                ioIndex.ToString(),
                mappedValue.ToString(),
                "0", "0", "0");
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "配置IO映射失敗");
            return ActionResult.Failure($"配置IO映射失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> RobotSFreeAsync()
    {
        try
        {
            var result = await SendRobotCommandAsync("robotsfree");
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "機器人SFree失敗");
            return ActionResult.Failure($"機器人SFree失敗: {ex.Message}");
        }
    }

    public async Task<ActionResult> RobotSLockAsync()
    {
        try
        {
            var result = await SendRobotCommandAsync("robotslock");
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "機器人SLock失敗");
            return ActionResult.Failure($"機器人SLock失敗: {ex.Message}");
        }
    }

    private async Task<string> ReadResponseAsync()
    {
        if (_networkStream == null)
            return string.Empty;

        var buffer = new byte[1024];
        var bytesRead = await _networkStream.ReadAsync(buffer, 0, buffer.Length);
        return Encoding.UTF8.GetString(buffer, 0, bytesRead).Trim();
    }

    public async Task DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("斷開與 RC70 項目的連接");
            
            _networkStream?.Close();
            _tcpClient?.Close();
            _isConnected = false;
            
            _logger.LogInformation("已斷開與 RC70 項目的連接");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開連接時發生錯誤");
        }
    }

    public void Dispose()
    {
        DisconnectAsync().GetAwaiter().GetResult();
        _networkStream?.Dispose();
        _tcpClient?.Dispose();
    }
}