using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using IndustrialAutomation.InterfaceAdapters.Commands;
using IndustrialAutomation.Infrastructure.Controllers;
using IndustrialAutomation.Application.Services;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public class NavigationViewModel : INotifyPropertyChanged
{
    private readonly ILogger<NavigationViewModel> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly SimplePlcController? _plcController;
    private readonly RobotConnectionService? _robotConnectionService;
    private object? _currentContent;
    private NavigationItem? _selectedNavigationItem;

    // 雷射監控相關
    private CancellationTokenSource? _laserMonitorCts;
    private bool _isLaserMonitorEnabled;
    private int _laserValue;
    private string _laserMonitorButtonText = "開啟";

    // 全局狀態監控相關
    private CancellationTokenSource? _statusMonitorCts;
    private bool _isConnected;
    private bool _isOperating;
    private bool _hasError;
    private string _errorCode = "0000";
    private string _controllerReply = "#GetStatus,001000000010,0000";

    public NavigationViewModel(ILogger<NavigationViewModel> logger, IServiceProvider serviceProvider)
    {
        _logger = logger;
        _serviceProvider = serviceProvider;

        // 嘗試獲取服務
        try
        {
            _plcController = serviceProvider.GetService<SimplePlcController>();
            _robotConnectionService = serviceProvider.GetService<RobotConnectionService>();
        }
        catch
        {
            _logger.LogWarning("無法獲取部分服務");
        }

        InitializeNavigation();
        NavigateCommand = new RelayCommand<NavigationItem>(Navigate);
        ToggleLaserMonitorCommand = new RelayCommand<object>(_ => ToggleLaserMonitor());

        // 啟動全局狀態監控
        StartStatusMonitor();
    }

    public ObservableCollection<NavigationItem> NavigationItems { get; } = new();
    
    public object? CurrentContent
    {
        get => _currentContent;
        set
        {
            _currentContent = value;
            OnPropertyChanged();
        }
    }

    public NavigationItem? SelectedNavigationItem
    {
        get => _selectedNavigationItem;
        set
        {
            _selectedNavigationItem = value;
            OnPropertyChanged();
        }
    }

    public ICommand NavigateCommand { get; }
    public ICommand ToggleLaserMonitorCommand { get; }

    #region 全局狀態屬性

    /// <summary>
    /// 連線狀態
    /// </summary>
    public bool IsConnected
    {
        get => _isConnected;
        set
        {
            if (_isConnected != value)
            {
                _isConnected = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// 運行狀態
    /// </summary>
    public bool IsOperating
    {
        get => _isOperating;
        set
        {
            if (_isOperating != value)
            {
                _isOperating = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// 錯誤狀態
    /// </summary>
    public bool HasError
    {
        get => _hasError;
        set
        {
            if (_hasError != value)
            {
                _hasError = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// 錯誤代碼
    /// </summary>
    public string ErrorCode
    {
        get => _errorCode;
        set
        {
            if (_errorCode != value)
            {
                _errorCode = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>
    /// 控制器回傳訊息
    /// </summary>
    public string ControllerReply
    {
        get => _controllerReply;
        set
        {
            if (_controllerReply != value)
            {
                _controllerReply = value;
                OnPropertyChanged();
            }
        }
    }

    #endregion

    #region 雷射監控屬性

    /// <summary>
    /// 雷射監控是否啟用
    /// </summary>
    public bool IsLaserMonitorEnabled
    {
        get => _isLaserMonitorEnabled;
        set
        {
            _isLaserMonitorEnabled = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 當前雷射值
    /// </summary>
    public int LaserValue
    {
        get => _laserValue;
        set
        {
            _laserValue = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 雷射監控按鈕文字
    /// </summary>
    public string LaserMonitorButtonText
    {
        get => _laserMonitorButtonText;
        set
        {
            _laserMonitorButtonText = value;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// 切換雷射監控開關
    /// </summary>
    private void ToggleLaserMonitor()
    {
        if (IsLaserMonitorEnabled)
        {
            StopLaserMonitor();
        }
        else
        {
            StartLaserMonitor();
        }
    }

    /// <summary>
    /// 啟動雷射監控
    /// </summary>
    private void StartLaserMonitor()
    {
        if (_plcController == null)
        {
            _logger.LogWarning("PLC 控制器未初始化，無法啟動雷射監控");
            return;
        }

        _laserMonitorCts = new CancellationTokenSource();
        IsLaserMonitorEnabled = true;
        LaserMonitorButtonText = "關閉";

        _logger.LogInformation("雷射監控已啟動");

        _ = Task.Run(async () =>
        {
            while (!_laserMonitorCts.Token.IsCancellationRequested)
            {
                try
                {
                    // 讀取雷射值 (EM5301 - 與 LaserCheckService 相同地址)
                    var result = await _plcController.ReadEmWordAsync("EM5301");
                    if (result.Success)
                    {
                        LaserValue = result.Value;
                    }

                    await Task.Delay(300, _laserMonitorCts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "讀取雷射值時發生錯誤");
                    await Task.Delay(1000, _laserMonitorCts.Token);
                }
            }
        });
    }

    /// <summary>
    /// 停止雷射監控
    /// </summary>
    private void StopLaserMonitor()
    {
        _laserMonitorCts?.Cancel();
        _laserMonitorCts?.Dispose();
        _laserMonitorCts = null;

        IsLaserMonitorEnabled = false;
        LaserMonitorButtonText = "開啟";
        LaserValue = 0;

        _logger.LogInformation("雷射監控已停止");
    }

    #endregion

    #region 全局狀態監控

    /// <summary>
    /// 啟動全局狀態監控
    /// </summary>
    private void StartStatusMonitor()
    {
        _statusMonitorCts = new CancellationTokenSource();

        _ = Task.Run(async () =>
        {
            while (!_statusMonitorCts.Token.IsCancellationRequested)
            {
                try
                {
                    UpdateGlobalStatus();
                    await Task.Delay(500, _statusMonitorCts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "更新全局狀態時發生錯誤");
                    await Task.Delay(1000, _statusMonitorCts.Token);
                }
            }
        });

        _logger.LogInformation("全局狀態監控已啟動");
    }

    /// <summary>
    /// 更新全局狀態
    /// </summary>
    private void UpdateGlobalStatus()
    {
        // 從 RobotConnectionService 獲取狀態
        if (_robotConnectionService != null)
        {
            IsConnected = _robotConnectionService.IsConnected;
            IsOperating = _robotConnectionService.IsExecutingAutoProcess;
        }

        // 從當前頁面獲取額外狀態（如果有的話）
        if (CurrentContent is RobotControlPageViewModel robotVm)
        {
            // 可以從其他 ViewModel 獲取狀態
        }
    }

    /// <summary>
    /// 停止全局狀態監控
    /// </summary>
    private void StopStatusMonitor()
    {
        _statusMonitorCts?.Cancel();
        _statusMonitorCts?.Dispose();
        _statusMonitorCts = null;
    }

    #endregion

    private void InitializeNavigation()
    {
        NavigationItems.Add(new NavigationItem("主畫面", "🏠", "Home", true));
        NavigationItems.Add(new NavigationItem("手臂控制", "🦾", "RobotControl", false));
        NavigationItems.Add(new NavigationItem("IO控制", "🔌", "IoControl", false));
        NavigationItems.Add(new NavigationItem("旋轉台", "🔄", "RotationTable", false));
        NavigationItems.Add(new NavigationItem("設定", "⚙️", "Settings", false));

        // 預設選中主畫面並載入內容
        SelectedNavigationItem = NavigationItems[0];
        CurrentContent = CreatePageContent("Home");
    }

    private void Navigate(NavigationItem? navigationItem)
    {
        if (navigationItem == null) return;

        try
        {
            _logger.LogInformation("導航至頁面: {PageName}", navigationItem.DisplayName);

            // 取消所有項目的選中狀態
            foreach (var item in NavigationItems)
            {
                item.IsSelected = false;
            }

            // 設置當前項目為選中狀態
            navigationItem.IsSelected = true;
            SelectedNavigationItem = navigationItem;

            // 根據頁面類型創建相應的內容
            CurrentContent = CreatePageContent(navigationItem.PageKey);
            
            _logger.LogInformation("頁面導航完成: {PageName}", navigationItem.DisplayName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "頁面導航失敗: {PageName}", navigationItem.DisplayName);
        }
    }

    private object CreatePageContent(string pageKey)
    {
        return pageKey switch
        {
            "Home" => _serviceProvider.GetRequiredService<DashboardPageViewModel>(),
            "RobotControl" => _serviceProvider.GetRequiredService<RobotControlPageViewModel>(),
            "IoControl" => _serviceProvider.GetRequiredService<IoControlPageViewModel>(),
            "RotationTable" => _serviceProvider.GetRequiredService<RotationTableViewModel>(),
            "Settings" => _serviceProvider.GetRequiredService<SettingsPageViewModel>(),
            _ => _serviceProvider.GetRequiredService<DashboardPageViewModel>()
        };
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class NavigationItem : INotifyPropertyChanged
{
    private bool _isSelected;

    public NavigationItem(string displayName, string icon, string pageKey, bool isSelected = false)
    {
        DisplayName = displayName;
        Icon = icon;
        PageKey = pageKey;
        IsSelected = isSelected;
    }

    public string DisplayName { get; }
    public string Icon { get; }
    public string PageKey { get; }
    
    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}


