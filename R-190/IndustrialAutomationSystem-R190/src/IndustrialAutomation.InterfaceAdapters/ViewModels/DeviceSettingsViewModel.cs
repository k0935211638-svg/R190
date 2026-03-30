using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO.Ports;
using System.Linq;
using System.Net;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public class DeviceSettingsViewModel : INotifyPropertyChanged
{
    private readonly IDeviceSettingsService _settingsService;
    private readonly ILogger<DeviceSettingsViewModel> _logger;

    // Epson 機械手臂設定
    private string _epsonIpAddress = "192.168.0.100";
    private int _epsonPort = 202;
    private int _epsonTimeout = 5000;

    // Keyence PLC 設定
    private string _keyenceIpAddress = "192.168.1.101";
    private int _keyencePort = 8501;
    private int _keyenceTimeout = 3000;

    // IO 模組設定
    private string _ioComPort = "COM3";
    private ObservableCollection<string> _availableComPorts = new();
    private int _ioBaudRate = 9600;
    private ObservableCollection<int> _availableBaudRates = new()
    {
        1200, 2400, 4800, 9600, 19200, 38400, 57600, 115200
    };
    private int _ioTimeout = 2000;

    // 狀態屬性
    private bool _isSettingsModified = false;
    private string _statusMessage = "";
    private bool _isSaving = false;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected virtual bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    public string EpsonIpAddress
    {
        get => _epsonIpAddress;
        set 
        {
            if (SetField(ref _epsonIpAddress, value))
            {
                OnEpsonIpAddressChanged(value);
            }
        }
    }

    public int EpsonPort
    {
        get => _epsonPort;
        set
        {
            if (SetField(ref _epsonPort, value))
            {
                OnEpsonPortChanged(value);
            }
        }
    }

    public int EpsonTimeout
    {
        get => _epsonTimeout;
        set
        {
            if (SetField(ref _epsonTimeout, value))
            {
                OnEpsonTimeoutChanged(value);
            }
        }
    }

    public string KeyenceIpAddress
    {
        get => _keyenceIpAddress;
        set
        {
            if (SetField(ref _keyenceIpAddress, value))
            {
                OnKeyenceIpAddressChanged(value);
            }
        }
    }

    public int KeyencePort
    {
        get => _keyencePort;
        set
        {
            if (SetField(ref _keyencePort, value))
            {
                OnKeyencePortChanged(value);
            }
        }
    }

    public int KeyenceTimeout
    {
        get => _keyenceTimeout;
        set
        {
            if (SetField(ref _keyenceTimeout, value))
            {
                OnKeyenceTimeoutChanged(value);
            }
        }
    }

    public string IoComPort
    {
        get => _ioComPort;
        set
        {
            if (SetField(ref _ioComPort, value))
            {
                OnIoComPortChanged(value);
            }
        }
    }

    public ObservableCollection<string> AvailableComPorts
    {
        get => _availableComPorts;
        set => SetField(ref _availableComPorts, value);
    }

    public int IoBaudRate
    {
        get => _ioBaudRate;
        set
        {
            if (SetField(ref _ioBaudRate, value))
            {
                OnIoBaudRateChanged(value);
            }
        }
    }

    public ObservableCollection<int> AvailableBaudRates
    {
        get => _availableBaudRates;
        set => SetField(ref _availableBaudRates, value);
    }

    public int IoTimeout
    {
        get => _ioTimeout;
        set
        {
            if (SetField(ref _ioTimeout, value))
            {
                OnIoTimeoutChanged(value);
            }
        }
    }

    public bool IsSettingsModified
    {
        get => _isSettingsModified;
        set => SetField(ref _isSettingsModified, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public bool IsSaving
    {
        get => _isSaving;
        set => SetField(ref _isSaving, value);
    }

    public DeviceSettingsViewModel(
        IDeviceSettingsService settingsService, 
        ILogger<DeviceSettingsViewModel> logger)
    {
        _settingsService = settingsService;
        _logger = logger;
        
        RefreshAvailableComPorts();
    }

    public async Task LoadSettingsAsync()
    {
        try
        {
            await _settingsService.LoadSettingsAsync();
            
            var epsonSettings = await _settingsService.GetEpsonRobotSettingsAsync();
            EpsonIpAddress = epsonSettings.IPAddress;
            EpsonPort = epsonSettings.Port;
            EpsonTimeout = epsonSettings.ConnectionTimeout;

            var keyenceSettings = await _settingsService.GetKeyencePlcSettingsAsync();
            KeyenceIpAddress = keyenceSettings.IPAddress;
            KeyencePort = keyenceSettings.Port;
            KeyenceTimeout = keyenceSettings.ConnectionTimeout;

            var ioSettings = await _settingsService.GetIoModuleSettingsAsync();
            IoComPort = ioSettings.ComPort;
            IoBaudRate = ioSettings.BaudRate;
            IoTimeout = ioSettings.Timeout;

            IsSettingsModified = false;
            StatusMessage = "設定已載入";
            
            _logger.LogInformation("設定已載入到 ViewModel");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "載入設定失敗");
            StatusMessage = $"載入設定失敗: {ex.Message}";
        }
    }

    public async Task SaveSettingsAsync()
    {
        if (!ValidateSettings())
            return;

        try
        {
            IsSaving = true;
            StatusMessage = "正在保存設定...";

            // 更新 Epson 設定
            var epsonSettings = new DeviceConnectionSettings
            {
                IPAddress = EpsonIpAddress,
                Port = EpsonPort,
                ConnectionTimeout = EpsonTimeout
            };
            await _settingsService.UpdateEpsonRobotSettingsAsync(epsonSettings);

            // 更新 Keyence PLC 設定
            var keyenceSettings = new DeviceConnectionSettings
            {
                IPAddress = KeyenceIpAddress,
                Port = KeyencePort,
                ConnectionTimeout = KeyenceTimeout
            };
            await _settingsService.UpdateKeyencePlcSettingsAsync(keyenceSettings);

            // 更新 IO 模組設定
            var ioSettings = new SerialConnectionSettings
            {
                ComPort = IoComPort,
                BaudRate = IoBaudRate,
                Timeout = IoTimeout
            };
            await _settingsService.UpdateIoModuleSettingsAsync(ioSettings);

            // 保存到檔案
            var result = await _settingsService.SaveSettingsAsync();
            
            if (result.IsSuccess)
            {
                IsSettingsModified = false;
                StatusMessage = "設定保存成功";
                _logger.LogInformation("設定保存成功");
            }
            else
            {
                StatusMessage = $"保存失敗: {result.Message}";
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存設定時發生異常");
            StatusMessage = $"保存異常: {ex.Message}";
        }
        finally
        {
            IsSaving = false;
        }
    }

    private void ResetToDefault()
    {
        // 重設為預設值
        EpsonIpAddress = "192.168.0.100";
        EpsonPort = 202;
        EpsonTimeout = 5000;

        KeyenceIpAddress = "192.168.1.101";
        KeyencePort = 8501;
        KeyenceTimeout = 3000;

        IoComPort = "COM3";
        IoBaudRate = 9600;
        IoTimeout = 2000;

        IsSettingsModified = true;
        StatusMessage = "已重設為預設值";
    }

    private async Task ReloadSettingsAsync()
    {
        await LoadSettingsAsync();
    }

    private void RefreshComPorts()
    {
        RefreshAvailableComPorts();
    }

    private void OnEpsonIpAddressChanged(string value)
    {
        IsSettingsModified = true;
        ValidateEpsonSettings();
    }

    private void OnEpsonPortChanged(int value)
    {
        IsSettingsModified = true;
        ValidateEpsonSettings();
    }

    private void OnEpsonTimeoutChanged(int value)
    {
        IsSettingsModified = true;
    }

    private void OnKeyenceIpAddressChanged(string value)
    {
        IsSettingsModified = true;
        ValidateKeyenceSettings();
    }

    private void OnKeyencePortChanged(int value)
    {
        IsSettingsModified = true;
        ValidateKeyenceSettings();
    }

    private void OnKeyenceTimeoutChanged(int value)
    {
        IsSettingsModified = true;
    }

    private void OnIoComPortChanged(string value)
    {
        IsSettingsModified = true;
    }

    private void OnIoBaudRateChanged(int value)
    {
        IsSettingsModified = true;
    }

    private void OnIoTimeoutChanged(int value)
    {
        IsSettingsModified = true;
    }

    private bool ValidateSettings()
    {
        if (!ValidateEpsonSettings() || !ValidateKeyenceSettings() || !ValidateIoSettings())
        {
            return false;
        }

        return true;
    }

    private bool ValidateEpsonSettings()
    {
        if (string.IsNullOrWhiteSpace(EpsonIpAddress))
        {
            StatusMessage = "Epson IP 地址不能為空";
            return false;
        }

        if (!IPAddress.TryParse(EpsonIpAddress, out _))
        {
            StatusMessage = "Epson IP 地址格式不正確";
            return false;
        }

        if (EpsonPort < 1 || EpsonPort > 65535)
        {
            StatusMessage = "Epson 連接埠必須在 1-65535 範圍內";
            return false;
        }

        return true;
    }

    private bool ValidateKeyenceSettings()
    {
        if (string.IsNullOrWhiteSpace(KeyenceIpAddress))
        {
            StatusMessage = "Keyence IP 地址不能為空";
            return false;
        }

        if (!IPAddress.TryParse(KeyenceIpAddress, out _))
        {
            StatusMessage = "Keyence IP 地址格式不正確";
            return false;
        }

        if (KeyencePort < 1 || KeyencePort > 65535)
        {
            StatusMessage = "Keyence 連接埠必須在 1-65535 範圍內";
            return false;
        }

        return true;
    }

    private bool ValidateIoSettings()
    {
        if (string.IsNullOrWhiteSpace(IoComPort))
        {
            StatusMessage = "IO 模組串列埠不能為空";
            return false;
        }

        if (IoBaudRate <= 0)
        {
            StatusMessage = "IO 模組鮑率必須大於 0";
            return false;
        }

        return true;
    }

    private void RefreshAvailableComPorts()
    {
        try
        {
            AvailableComPorts.Clear();
            var ports = SerialPort.GetPortNames();
            
            if (ports.Length == 0)
            {
                AvailableComPorts.Add("COM1");
                AvailableComPorts.Add("COM2");
                AvailableComPorts.Add("COM3");
                AvailableComPorts.Add("COM4");
                AvailableComPorts.Add("COM5");
                AvailableComPorts.Add("COM6");
                AvailableComPorts.Add("COM7");
                AvailableComPorts.Add("COM8");
                _logger.LogWarning("未檢測到 COM 端口，使用預設選項");
            }
            else
            {
                foreach (var port in ports.OrderBy(p => p))
                {
                    AvailableComPorts.Add(port);
                }
                _logger.LogInformation("檢測到 {Count} 個 COM 端口: {Ports}", ports.Length, string.Join(", ", ports));
            }
            
            if (!AvailableComPorts.Contains(IoComPort))
            {
                AvailableComPorts.Add(IoComPort);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "刷新 COM 端口列表失敗");
            StatusMessage = $"刷新 COM 端口失敗: {ex.Message}";
            
            if (AvailableComPorts.Count == 0)
            {
                AvailableComPorts.Add("COM3");
            }
        }
    }

    // 簡單的命令實現
    public ICommand SaveSettingsCommand => new DelegateCommand(async () => await SaveSettingsAsync());
    public ICommand ResetToDefaultCommand => new DelegateCommand(ResetToDefault);
    public ICommand ReloadSettingsCommand => new DelegateCommand(async () => await ReloadSettingsAsync());
    public ICommand RefreshComPortsCommand => new DelegateCommand(RefreshComPorts);
}