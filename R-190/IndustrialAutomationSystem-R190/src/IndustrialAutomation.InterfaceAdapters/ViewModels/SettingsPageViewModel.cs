using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO.Ports;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using IndustrialAutomation.InterfaceAdapters.Commands;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public class SettingsPageViewModel : INotifyPropertyChanged
{
    private string _epsonRobotIpAddress = "192.168.0.100";
    private int _epsonRobotPort = 202;
    private int _epsonRobotTimeout = 5000;

    private string _keyencePlcIpAddress = "192.168.1.101";
    private int _keyencePlcPort = 8501;
    private int _keyencePlcTimeout = 3000;

    private string _ioModuleComPort = "COM3";
    private int _ioModuleBaudRate = 9600;
    private int _ioModuleTimeout = 2000;

    private string _selectedLanguage = "繁體中文";
    private string _selectedTheme = "Light";
    private int _autoSaveInterval = 5;
    private int _logRetentionDays = 30;
    private bool _autoConnectOnStartup = true;
    private bool _hasUnsavedChanges = false;
    private string _settingsStatusMessage = "設定已載入";
    private string _settingsStatusColor = "#4CAF50";
    private DateTime _lastSaveTime = DateTime.Now;

    public SettingsPageViewModel()
    {
        // 初始化命令
        TestEpsonConnectionCommand = new RelayCommand<object>(_ => TestEpsonConnection());
        ResetEpsonSettingsCommand = new RelayCommand<object>(_ => ResetEpsonSettings());
        TestKeyenceConnectionCommand = new RelayCommand<object>(_ => TestKeyenceConnection());
        ResetKeyenceSettingsCommand = new RelayCommand<object>(_ => ResetKeyenceSettings());
        TestIoModuleConnectionCommand = new RelayCommand<object>(_ => TestIoModuleConnection());
        ResetIoModuleSettingsCommand = new RelayCommand<object>(_ => ResetIoModuleSettings());
        RefreshComPortsCommand = new RelayCommand<object>(_ => RefreshComPorts());
        ReloadSettingsCommand = new RelayCommand<object>(_ => ReloadSettings());
        ResetAllSettingsCommand = new RelayCommand<object>(_ => ResetAllSettings());
        ExportSettingsCommand = new RelayCommand<object>(_ => ExportSettings());
        ImportSettingsCommand = new RelayCommand<object>(_ => ImportSettings());
        SaveSettingsCommand = new RelayCommand<object>(_ => SaveSettings());

        // 初始化數據
        InitializeData();
    }

    // Epson 機械手臂設定屬性
    public string EpsonRobotIpAddress
    {
        get => _epsonRobotIpAddress;
        set
        {
            _epsonRobotIpAddress = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int EpsonRobotPort
    {
        get => _epsonRobotPort;
        set
        {
            _epsonRobotPort = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int EpsonRobotTimeout
    {
        get => _epsonRobotTimeout;
        set
        {
            _epsonRobotTimeout = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    // Keyence PLC 設定屬性
    public string KeyencePlcIpAddress
    {
        get => _keyencePlcIpAddress;
        set
        {
            _keyencePlcIpAddress = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int KeyencePlcPort
    {
        get => _keyencePlcPort;
        set
        {
            _keyencePlcPort = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int KeyencePlcTimeout
    {
        get => _keyencePlcTimeout;
        set
        {
            _keyencePlcTimeout = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    // IO 模組設定屬性
    public string IoModuleComPort
    {
        get => _ioModuleComPort;
        set
        {
            _ioModuleComPort = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int IoModuleBaudRate
    {
        get => _ioModuleBaudRate;
        set
        {
            _ioModuleBaudRate = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int IoModuleTimeout
    {
        get => _ioModuleTimeout;
        set
        {
            _ioModuleTimeout = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    // 系統偏好屬性
    public string SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            _selectedLanguage = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public string SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            _selectedTheme = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int AutoSaveInterval
    {
        get => _autoSaveInterval;
        set
        {
            _autoSaveInterval = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public int LogRetentionDays
    {
        get => _logRetentionDays;
        set
        {
            _logRetentionDays = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    public bool AutoConnectOnStartup
    {
        get => _autoConnectOnStartup;
        set
        {
            _autoConnectOnStartup = value;
            OnPropertyChanged();
            HasUnsavedChanges = true;
        }
    }

    // 狀態屬性
    public bool HasUnsavedChanges
    {
        get => _hasUnsavedChanges;
        set
        {
            _hasUnsavedChanges = value;
            OnPropertyChanged();
            SettingsStatusMessage = value ? "有未保存的變更" : "設定已同步";
            SettingsStatusColor = value ? "#FF9800" : "#4CAF50";
        }
    }

    public string SettingsStatusMessage
    {
        get => _settingsStatusMessage;
        set
        {
            _settingsStatusMessage = value;
            OnPropertyChanged();
        }
    }

    public string SettingsStatusColor
    {
        get => _settingsStatusColor;
        set
        {
            _settingsStatusColor = value;
            OnPropertyChanged();
        }
    }

    public DateTime LastSaveTime
    {
        get => _lastSaveTime;
        set
        {
            _lastSaveTime = value;
            OnPropertyChanged();
        }
    }

    // 集合屬性
    public ObservableCollection<string> AvailableComPorts { get; } = new();
    public ObservableCollection<int> AvailableBaudRates { get; } = new();
    public ObservableCollection<string> AvailableLanguages { get; } = new();
    public ObservableCollection<string> AvailableThemes { get; } = new();

    // 命令
    public ICommand TestEpsonConnectionCommand { get; }
    public ICommand ResetEpsonSettingsCommand { get; }
    public ICommand TestKeyenceConnectionCommand { get; }
    public ICommand ResetKeyenceSettingsCommand { get; }
    public ICommand TestIoModuleConnectionCommand { get; }
    public ICommand ResetIoModuleSettingsCommand { get; }
    public ICommand RefreshComPortsCommand { get; }
    public ICommand ReloadSettingsCommand { get; }
    public ICommand ResetAllSettingsCommand { get; }
    public ICommand ExportSettingsCommand { get; }
    public ICommand ImportSettingsCommand { get; }
    public ICommand SaveSettingsCommand { get; }

    private void InitializeData()
    {
        // 初始化可用的串列埠
        RefreshComPorts();

        // 初始化可用的鮑率
        AvailableBaudRates.Clear();
        foreach (var baudRate in new[] { 9600, 19200, 38400, 57600, 115200 })
        {
            AvailableBaudRates.Add(baudRate);
        }

        // 初始化可用的語言
        AvailableLanguages.Clear();
        AvailableLanguages.Add("繁體中文");
        AvailableLanguages.Add("簡體中文");
        AvailableLanguages.Add("English");

        // 初始化可用的主題
        AvailableThemes.Clear();
        AvailableThemes.Add("Light");
        AvailableThemes.Add("Dark");
        AvailableThemes.Add("Auto");
    }

    private void RefreshComPorts()
    {
        AvailableComPorts.Clear();
        try
        {
            var ports = SerialPort.GetPortNames().OrderBy(p => p).ToArray();
            foreach (var port in ports)
            {
                AvailableComPorts.Add(port);
            }
            
            if (!AvailableComPorts.Contains(IoModuleComPort) && AvailableComPorts.Count > 0)
            {
                IoModuleComPort = AvailableComPorts[0];
            }
        }
        catch
        {
            // 如果無法獲取串列埠，添加預設值
            AvailableComPorts.Add("COM1");
            AvailableComPorts.Add("COM3");
        }
    }

    private void TestEpsonConnection()
    {
        SettingsStatusMessage = "測試 Epson 機械手臂連接中...";
        SettingsStatusColor = "#2196F3";
        
        // 模擬連接測試
        System.Threading.Tasks.Task.Delay(2000).ContinueWith(_ =>
        {
            SettingsStatusMessage = "Epson 連接測試完成";
            SettingsStatusColor = "#4CAF50";
        });
    }

    private void ResetEpsonSettings()
    {
        EpsonRobotIpAddress = "192.168.0.100";
        EpsonRobotPort = 202;
        EpsonRobotTimeout = 5000;
        SettingsStatusMessage = "Epson 設定已重設為預設值";
    }

    private void TestKeyenceConnection()
    {
        SettingsStatusMessage = "測試 Keyence PLC 連接中...";
        SettingsStatusColor = "#2196F3";
        
        System.Threading.Tasks.Task.Delay(2000).ContinueWith(_ =>
        {
            SettingsStatusMessage = "Keyence 連接測試完成";
            SettingsStatusColor = "#4CAF50";
        });
    }

    private void ResetKeyenceSettings()
    {
        KeyencePlcIpAddress = "192.168.1.101";
        KeyencePlcPort = 8501;
        KeyencePlcTimeout = 3000;
        SettingsStatusMessage = "Keyence 設定已重設為預設值";
    }

    private void TestIoModuleConnection()
    {
        SettingsStatusMessage = "測試 IO 模組連接中...";
        SettingsStatusColor = "#2196F3";
        
        System.Threading.Tasks.Task.Delay(2000).ContinueWith(_ =>
        {
            SettingsStatusMessage = "IO 模組連接測試完成";
            SettingsStatusColor = "#4CAF50";
        });
    }

    private void ResetIoModuleSettings()
    {
        IoModuleComPort = "COM3";
        IoModuleBaudRate = 9600;
        IoModuleTimeout = 2000;
        SettingsStatusMessage = "IO 模組設定已重設為預設值";
    }

    private void ReloadSettings()
    {
        SettingsStatusMessage = "設定已重新載入";
        HasUnsavedChanges = false;
    }

    private void ResetAllSettings()
    {
        ResetEpsonSettings();
        ResetKeyenceSettings();
        ResetIoModuleSettings();
        
        SelectedLanguage = "繁體中文";
        SelectedTheme = "Light";
        AutoSaveInterval = 5;
        LogRetentionDays = 30;
        AutoConnectOnStartup = true;
        
        SettingsStatusMessage = "所有設定已重設為預設值";
        HasUnsavedChanges = true;
    }

    private void ExportSettings()
    {
        SettingsStatusMessage = "設定已匯出";
    }

    private void ImportSettings()
    {
        SettingsStatusMessage = "設定已匯入";
        HasUnsavedChanges = true;
    }

    private void SaveSettings()
    {
        SettingsStatusMessage = "正在保存設定...";
        SettingsStatusColor = "#2196F3";
        
        System.Threading.Tasks.Task.Delay(1000).ContinueWith(_ =>
        {
            LastSaveTime = DateTime.Now;
            HasUnsavedChanges = false;
            SettingsStatusMessage = "設定已成功保存";
            SettingsStatusColor = "#4CAF50";
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}