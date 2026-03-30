using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.Services;

/// <summary>
/// 应用程序设置服务 - 用于保存和读取用户设置
/// </summary>
public class AppSettingsService
{
    private readonly ILogger<AppSettingsService> _logger;
    private readonly string _settingsFilePath;
    private UserSettings _currentSettings;

    public AppSettingsService(ILogger<AppSettingsService> logger)
    {
        _logger = logger;

        // 设置文件保存在用户文档目录
        var appDataPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "IndustrialAutomation");

        Directory.CreateDirectory(appDataPath);
        _settingsFilePath = Path.Combine(appDataPath, "UserSettings.json");

        _currentSettings = new UserSettings();
        LoadSettings();
    }

    /// <summary>
    /// 加载设置
    /// </summary>
    public void LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                var json = File.ReadAllText(_settingsFilePath);
                var settings = JsonSerializer.Deserialize<UserSettings>(json);

                if (settings != null)
                {
                    _currentSettings = settings;
                    _logger.LogInformation("✅ 用户设置已加载: {Path}", _settingsFilePath);
                }
            }
            else
            {
                _logger.LogInformation("设置文件不存在，使用默认设置");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ 加载用户设置失败，使用默认设置");
            _currentSettings = new UserSettings();
        }
    }

    /// <summary>
    /// 保存设置
    /// </summary>
    public async Task SaveSettingsAsync()
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            var json = JsonSerializer.Serialize(_currentSettings, options);
            await File.WriteAllTextAsync(_settingsFilePath, json);

            _logger.LogInformation("✅ 用户设置已保存: {Path}", _settingsFilePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ 保存用户设置失败");
        }
    }

    /// <summary>
    /// 条码扫描器 COM 口
    /// </summary>
    public string BarcodeScannerComPort
    {
        get => _currentSettings.BarcodeScannerComPort ?? string.Empty;
        set
        {
            _currentSettings.BarcodeScannerComPort = value;
            _ = SaveSettingsAsync();
        }
    }

    /// <summary>
    /// 机器人 IP 地址
    /// </summary>
    public string RobotIPAddress
    {
        get => _currentSettings.RobotIPAddress ?? "192.168.0.100";
        set
        {
            _currentSettings.RobotIPAddress = value;
            _ = SaveSettingsAsync();
        }
    }

    /// <summary>
    /// PLC IP 地址
    /// </summary>
    public string PLCIPAddress
    {
        get => _currentSettings.PLCIPAddress ?? "192.168.0.101";
        set
        {
            _currentSettings.PLCIPAddress = value;
            _ = SaveSettingsAsync();
        }
    }

}

/// <summary>
/// 用户设置数据类
/// </summary>
public class UserSettings
{
    /// <summary>
    /// 条码扫描器 COM 口
    /// </summary>
    public string? BarcodeScannerComPort { get; set; }

    /// <summary>
    /// 机器人 IP 地址
    /// </summary>
    public string? RobotIPAddress { get; set; }

    /// <summary>
    /// PLC IP 地址
    /// </summary>
    public string? PLCIPAddress { get; set; }

}
