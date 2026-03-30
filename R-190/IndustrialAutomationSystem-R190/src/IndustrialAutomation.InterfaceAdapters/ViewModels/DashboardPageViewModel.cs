using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Windows.Media.Imaging;
using IndustrialAutomation.InterfaceAdapters.Commands;
using IndustrialAutomation.Application.UseCases;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.Services;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public class DashboardPageViewModel : INotifyPropertyChanged
{
    private readonly DeviceManagementUseCase? _deviceManagementUseCase;
    private readonly IEpsonRobotController? _robotController;
    private readonly IMainProcessService? _mainProcess;
    private readonly IErrorHandlerService? _errorHandler;
    private readonly ILogger<DashboardPageViewModel>? _logger;
    private readonly IVisionService? _visionService;
    private readonly IRobotStationService? _robotStation;

    private bool _isConnected = false;
    private CancellationTokenSource? _autoRunCts;

    // 自動流程狀態
    private string _cycleButtonText = "開始";
    private string _cycleButtonColor = "#28A745"; // 綠色
    private bool _bypassConveyorHandshake = false;

    // 視覺控制狀態
    private string _visionStatusText = "待機";
    private string _visionStatusColor = "#888888";
    private string _visionDeltaX = "---";
    private string _visionDeltaY = "---";
    private string _visionDeltaU = "---";
    private string _visionJudge = "---";
    private string _calibrationStatus = "未校正";
    private BitmapImage? _visionResultImage;
    private bool _isVisionBusy;

    public DashboardPageViewModel(
        DeviceManagementUseCase? deviceManagementUseCase = null,
        IEpsonRobotController? robotController = null,
        IMainProcessService? mainProcess = null,
        IErrorHandlerService? errorHandler = null,
        ILogger<DashboardPageViewModel>? logger = null,
        IVisionService? visionService = null,
        IRobotStationService? robotStation = null)
    {
        _deviceManagementUseCase = deviceManagementUseCase;
        _robotController = robotController;
        _mainProcess = mainProcess;
        _errorHandler = errorHandler;
        _logger = logger;
        _visionService = visionService;
        _robotStation = robotStation;

        // 初始化命令
        ConnectDevicesCommand = new RelayCommand<object>(_ => ConnectDevicesAsync());
        StartWorkflowCommand = new RelayCommand<object>(_ => StartWorkflow());
        OpenManualControlCommand = new RelayCommand<object>(_ => OpenManualControl());
        OpenSettingsCommand = new RelayCommand<object>(_ => OpenSettings());
        ViewAllLogsCommand = new RelayCommand<object>(_ => ViewAllLogs());
        ToggleAutoRunCommand = new RelayCommand<object>(_ => ToggleAutoRun());
        ResetErrorCommand = new RelayCommand<object>(_ => ResetError());

        // 視覺控制命令
        ConnectVisionCommand = new RelayCommand<object>(_ => ConnectVisionAsync(), _ => !_isVisionBusy);
        TestVisionCommand = new RelayCommand<object>(_ => TestVisionAsync(), _ => !_isVisionBusy);
        ManualPickCommand = new RelayCommand<object>(_ => ManualPickAsync(), _ => !_isVisionBusy);
        Calibrate0Command = new RelayCommand<object>(_ => Calibrate0Async(), _ => !_isVisionBusy);
        Calibrate90Command = new RelayCommand<object>(_ => Calibrate90Async(), _ => !_isVisionBusy);

        // 嘗試載入校正檔
        if (_visionService != null)
        {
            if (_visionService.LoadCalibration())
                _calibrationStatus = "已校正";
        }

        // 初始化數據
        InitializeData();

        // 訂閱錯誤處理服務事件
        if (_errorHandler != null)
        {
            _errorHandler.ErrorStateChanged += OnErrorStateChanged;
        }

        // 定期更新狀態顯示
        _ = Task.Run(async () =>
        {
            while (true)
            {
                UpdateStatus();
                await Task.Delay(500);
            }
        });
    }

    // 命令
    public ICommand ConnectDevicesCommand { get; }
    public ICommand StartWorkflowCommand { get; }
    public ICommand OpenManualControlCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand ViewAllLogsCommand { get; }
    public ICommand ToggleAutoRunCommand { get; }
    public ICommand ResetErrorCommand { get; }

    // 視覺控制命令
    public ICommand ConnectVisionCommand { get; }
    public ICommand TestVisionCommand { get; }
    public ICommand ManualPickCommand { get; }
    public ICommand Calibrate0Command { get; }
    public ICommand Calibrate90Command { get; }

    // ===== 自動流程屬性 =====

    /// <summary>開始/暫停/繼續 按鈕文字</summary>
    public string CycleButtonText
    {
        get => _cycleButtonText;
        set
        {
            if (_cycleButtonText != value)
            {
                _cycleButtonText = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>按鈕顏色</summary>
    public string CycleButtonColor
    {
        get => _cycleButtonColor;
        set
        {
            if (_cycleButtonColor != value)
            {
                _cycleButtonColor = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Bypass 輸送交握</summary>
    public bool BypassConveyorHandshake
    {
        get => _bypassConveyorHandshake;
        set
        {
            if (_bypassConveyorHandshake != value)
            {
                _bypassConveyorHandshake = value;
                OnPropertyChanged();
            }
        }
    }

    // ===== 錯誤狀態屬性 =====

    /// <summary>是否有錯誤</summary>
    public bool HasError => _errorHandler?.HasError ?? false;

    /// <summary>錯誤代碼顯示</summary>
    public string ErrorCodeDisplay => _errorHandler?.CurrentErrorCode?.ToString() ?? "----";

    /// <summary>錯誤訊息</summary>
    public string ErrorMessage => _errorHandler?.CurrentErrorMessage ?? string.Empty;

    /// <summary>錯誤處理建議</summary>
    public string ErrorSolution => _errorHandler?.CurrentErrorSolution ?? string.Empty;

    // ===== 自動流程控制 =====

    /// <summary>切換自動流程（開始/暫停/繼續）</summary>
    private void ToggleAutoRun()
    {
        if (_mainProcess == null)
        {
            _logger?.LogWarning("MainProcessService 未注入");
            return;
        }

        var state = _mainProcess.State;

        switch (state)
        {
            case ProcessState.Idle:
            case ProcessState.Error:
                // 開始
                StartAutoRun();
                break;

            case ProcessState.Running:
                // 暫停
                _ = _mainProcess.PauseAsync();
                CycleButtonText = "繼續";
                CycleButtonColor = "#FFC107"; // 黃色
                _logger?.LogInformation("自動流程已暫停");
                break;

            case ProcessState.Paused:
                // 繼續
                _ = _mainProcess.ResumeAsync();
                CycleButtonText = "暫停";
                CycleButtonColor = "#FFC107"; // 黃色
                _logger?.LogInformation("自動流程已繼續");
                break;

            case ProcessState.Stopping:
                _logger?.LogWarning("流程正在停止中...");
                break;
        }
    }

    /// <summary>啟動自動流程</summary>
    private void StartAutoRun()
    {
        if (_mainProcess == null) return;

        _autoRunCts = new CancellationTokenSource();
        CycleButtonText = "暫停";
        CycleButtonColor = "#FFC107"; // 黃色

        _logger?.LogInformation("===== 自動流程啟動 =====");

        _ = Task.Run(async () =>
        {
            try
            {
                await _mainProcess.StartAsync(_autoRunCts.Token);
            }
            catch (OperationCanceledException)
            {
                _logger?.LogInformation("自動流程已取消");
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "自動流程發生異常");
            }
            finally
            {
                // 流程結束，恢復按鈕狀態
                CycleButtonText = "開始";
                CycleButtonColor = "#28A745"; // 綠色
                _logger?.LogInformation("===== 自動流程結束 =====");
            }
        });
    }

    /// <summary>停止自動流程</summary>
    public void StopAutoRun()
    {
        _autoRunCts?.Cancel();
        _ = _mainProcess?.StopAsync();
        CycleButtonText = "開始";
        CycleButtonColor = "#28A745"; // 綠色
        _logger?.LogInformation("自動流程已停止");
    }

    /// <summary>復歸錯誤</summary>
    private void ResetError()
    {
        _errorHandler?.AcknowledgeError();
        _logger?.LogInformation("操作員按下復歸鈕");
    }

    /// <summary>錯誤狀態變更處理</summary>
    private async void OnErrorStateChanged(object? sender, ErrorStateChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasError));
        OnPropertyChanged(nameof(ErrorCodeDisplay));
        OnPropertyChanged(nameof(ErrorMessage));
        OnPropertyChanged(nameof(ErrorSolution));

        if (e.HasError)
        {
            _logger?.LogWarning("錯誤發生: [{Code}] {Message}", e.ErrorCode, e.Message);

            // 跳出錯誤視窗（需在 UI 執行緒）
            // 使用 YesNoCancel: Yes=重試, No=跳過, Cancel=停止
            try
            {
                await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
                {
                    var result = System.Windows.MessageBox.Show(
                        $"錯誤代碼: {e.ErrorCode}\n\n" +
                        $"{e.Message}\n\n" +
                        $"處理建議: {e.Solution}\n\n" +
                        $"━━━━━━━━━━━━━━━━━━━━━━━━\n" +
                        $"【是(Y)】重試此動作\n" +
                        $"【否(N)】跳過此步驟\n" +
                        $"【取消】停止整個流程",
                        "錯誤處理",
                        System.Windows.MessageBoxButton.YesNoCancel,
                        System.Windows.MessageBoxImage.Error);

                    // 根據用戶選擇設定 ErrorAction
                    if (_errorHandler != null)
                    {
                        ErrorAction action = result switch
                        {
                            System.Windows.MessageBoxResult.Yes => ErrorAction.Retry,
                            System.Windows.MessageBoxResult.No => ErrorAction.Skip,
                            _ => ErrorAction.Stop // Cancel 或關閉視窗
                        };

                        _logger?.LogInformation("操作員選擇: {Action}", action);
                        _errorHandler.SetErrorAction(action);

                        // 關閉紅燈和蜂鳴器
                        await _errorHandler.ClearAlarmAsync();
                    }
                });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "顯示錯誤視窗時發生異常");
            }
        }
    }

    /// <summary>更新狀態顯示</summary>
    private void UpdateStatus()
    {
        // 從控制器獲取實際連接狀態
        if (_robotController != null)
        {
            _isConnected = _robotController.IsConnected;
        }

        // 更新按鈕狀態（根據流程狀態）
        if (_mainProcess != null)
        {
            var state = _mainProcess.State;
            switch (state)
            {
                case ProcessState.Idle:
                    if (CycleButtonText != "開始")
                    {
                        CycleButtonText = "開始";
                        CycleButtonColor = "#28A745";
                    }
                    break;
                case ProcessState.Running:
                    if (CycleButtonText != "暫停")
                    {
                        CycleButtonText = "暫停";
                        CycleButtonColor = "#FFC107";
                    }
                    break;
                case ProcessState.Paused:
                    if (CycleButtonText != "繼續")
                    {
                        CycleButtonText = "繼續";
                        CycleButtonColor = "#FFC107";
                    }
                    break;
                case ProcessState.Error:
                    CycleButtonText = "開始";
                    CycleButtonColor = "#DC3545"; // 紅色
                    break;
            }
        }

        // 觸發屬性更新
        OnPropertyChanged(nameof(EpsonRobotStatus));
        OnPropertyChanged(nameof(EpsonRobotStatusColor));
        OnPropertyChanged(nameof(CurrentWorkStatus));
        OnPropertyChanged(nameof(CycleCount));
        OnPropertyChanged(nameof(VisionConnected));
        OnPropertyChanged(nameof(VisionConnectionStatus));
        OnPropertyChanged(nameof(VisionConnectionColor));
    }

    // 設備狀態屬性
    public string EpsonRobotStatus => _isConnected ? "已連接" : "未連接";
    public string EpsonRobotStatusText => "TBD";
    public string EpsonRobotStatusColor => _isConnected ? "#4CAF50" : "#F44336";

    public string KeyencePlcStatus => "未連接";
    public string KeyencePlcStatusText => "TBD";
    public string KeyencePlcStatusColor => "#F44336";

    public string IoModuleStatus => "未連接";
    public string IoModuleStatusText => "TBD";
    public string IoModuleStatusColor => "#F44336";

    // 統計數據屬性
    public int TodayOperationCount => 0;
    public double SuccessRate => 0.0;
    public string SystemUpTime => "00:00:00";
    public int ErrorCount => 0;

    public string CurrentWorkStatus => _mainProcess?.State switch
    {
        ProcessState.Running => "運行中",
        ProcessState.Paused => "已暫停",
        ProcessState.Error => "錯誤",
        ProcessState.Stopping => "停止中",
        _ => "待機中"
    };

    public int CycleCount => _mainProcess?.CycleCount ?? 0;

    // 工作流程屬性
    public string CurrentWorkflowName => "24BJ8 鎖螺絲站";
    public string CurrentWorkflowDescription => "PCBA 組裝自動流程";
    public double WorkflowProgress => 0.0;
    public string CurrentStepName => "等待開始";

    // ===== 視覺控制屬性 =====

    public bool VisionConnected => _visionService?.IsConnected ?? false;
    public string VisionConnectionStatus => VisionConnected ? "已連線" : "未連線";
    public string VisionConnectionColor => VisionConnected ? "#4CAF50" : "#888888";
    public string VisionConnectButtonText => VisionConnected ? "斷線視覺" : "連線視覺";

    public string VisionStatusText
    {
        get => _visionStatusText;
        set { if (_visionStatusText != value) { _visionStatusText = value; OnPropertyChanged(); } }
    }

    public string VisionStatusColor
    {
        get => _visionStatusColor;
        set { if (_visionStatusColor != value) { _visionStatusColor = value; OnPropertyChanged(); } }
    }

    public string VisionDeltaX
    {
        get => _visionDeltaX;
        set { if (_visionDeltaX != value) { _visionDeltaX = value; OnPropertyChanged(); } }
    }

    public string VisionDeltaY
    {
        get => _visionDeltaY;
        set { if (_visionDeltaY != value) { _visionDeltaY = value; OnPropertyChanged(); } }
    }

    public string VisionDeltaU
    {
        get => _visionDeltaU;
        set { if (_visionDeltaU != value) { _visionDeltaU = value; OnPropertyChanged(); } }
    }

    public string VisionJudge
    {
        get => _visionJudge;
        set { if (_visionJudge != value) { _visionJudge = value; OnPropertyChanged(); } }
    }

    public BitmapImage? VisionResultImage
    {
        get => _visionResultImage;
        set { _visionResultImage = value; OnPropertyChanged(); }
    }

    public string CalibrationStatus
    {
        get => _calibrationStatus;
        set { if (_calibrationStatus != value) { _calibrationStatus = value; OnPropertyChanged(); } }
    }

    // ===== 視覺控制方法 =====

    private async void ConnectVisionAsync()
    {
        if (_visionService == null) return;
        _isVisionBusy = true;

        try
        {
            if (_visionService.IsConnected)
            {
                await _visionService.DisconnectAsync();
                VisionStatusText = "已斷線";
                VisionStatusColor = "#888888";
            }
            else
            {
                VisionStatusText = "連線中...";
                VisionStatusColor = "#FF9800";
                var ok = await _visionService.ConnectAsync();
                VisionStatusText = ok ? "已連線" : "連線失敗";
                VisionStatusColor = ok ? "#4CAF50" : "#F44336";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "視覺連線異常");
            VisionStatusText = "連線異常";
            VisionStatusColor = "#F44336";
        }
        finally
        {
            _isVisionBusy = false;
            OnPropertyChanged(nameof(VisionConnected));
            OnPropertyChanged(nameof(VisionConnectionStatus));
            OnPropertyChanged(nameof(VisionConnectionColor));
            OnPropertyChanged(nameof(VisionConnectButtonText));
        }
    }

    private async void TestVisionAsync()
    {
        if (_visionService == null || !_visionService.IsConnected) return;
        _isVisionBusy = true;

        try
        {
            VisionStatusText = "拍照中...";
            VisionStatusColor = "#FF9800";

            var result = await _visionService.QueryOnceAsync();

            if (result == null)
            {
                VisionStatusText = "拍照失敗";
                VisionStatusColor = "#F44336";
                return;
            }

            // 更新補償值顯示
            VisionDeltaX = result.DeltaX.ToString("F3");
            VisionDeltaY = result.DeltaY.ToString("F3");
            VisionDeltaU = result.DeltaU.ToString("F3");
            VisionJudge = result.Ok ? "OK" : "NG";
            VisionStatusText = result.Ok ? "OK — 有料" : "NG — 無料";
            VisionStatusColor = result.Ok ? "#4CAF50" : "#F44336";

            // 載入比對結果照片
            LoadVisionResultImage(result.ImagePath);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "測試拍照異常");
            VisionStatusText = "拍照異常";
            VisionStatusColor = "#F44336";
        }
        finally
        {
            _isVisionBusy = false;
        }
    }

    /// <summary>
    /// 手動視覺取料完整流程：UpVision → 拍照 → GetCG_XYU → GoHome
    /// 每步驟獨立 CancellationTokenSource，避免手臂動作被提前取消
    /// </summary>
    private async void ManualPickAsync()
    {
        if (_visionService == null || _robotStation == null) return;
        if (!_visionService.IsConnected || !_robotStation.IsConnected) return;
        _isVisionBusy = true;

        try
        {
            // 1. 手臂到拍照位
            VisionStatusText = "移動到拍照位...";
            VisionStatusColor = "#FF9800";

            using var visionCts = new CancellationTokenSource(30000);
            var goResult = await _robotStation.GoToVisionAsync(visionCts.Token);
            if (!goResult.Success)
            {
                VisionStatusText = "移動失敗";
                VisionStatusColor = "#F44336";
                return;
            }

            // 2. 拍照取得補償值
            VisionStatusText = "拍照中...";

            var visionResult = await _visionService.QueryOnceAsync();
            if (visionResult == null)
            {
                VisionStatusText = "拍照失敗";
                VisionStatusColor = "#F44336";
                return;
            }

            VisionDeltaX = visionResult.DeltaX.ToString("F1");
            VisionDeltaY = visionResult.DeltaY.ToString("F1");
            VisionDeltaU = visionResult.DeltaU.ToString("F3");
            VisionJudge = visionResult.Ok ? "OK" : "NG";

            LoadVisionResultImage(visionResult.ImagePath);

            if (!visionResult.Ok)
            {
                VisionStatusText = "NG — 無料";
                VisionStatusColor = "#F44336";
                return;
            }

            // 3. 像素→手臂 mm 轉換
            if (!_visionService.IsCalibrated)
            {
                VisionStatusText = "尚未校正，無法取料";
                VisionStatusColor = "#F44336";
                return;
            }

            var (dX, dY, dU) = _visionService.ConvertToRobot(
                visionResult.DeltaX, visionResult.DeltaY, visionResult.DeltaU);

            _logger?.LogInformation(
                "[ManualPick] 轉換結果: pixel({PX:F1},{PY:F1}) → mm({DX:F3},{DY:F3}), angle={DU:F3}",
                visionResult.DeltaX, visionResult.DeltaY, dX, dY, dU);

            // 4. 視覺引導取料（送 mm 補償值給 RC）
            VisionStatusText = "取料中...";

            using var pickCts = new CancellationTokenSource(30000);
            var pickResult = await _robotStation.GetCG_XYUAsync(dX, dY, dU, pickCts.Token);

            if (!pickResult.Success)
            {
                VisionStatusText = "取料失敗";
                VisionStatusColor = "#F44336";
                return;
            }

            // 4. 回 Home
            VisionStatusText = "回Home...";

            using var homeCts = new CancellationTokenSource(15000);
            await _robotStation.GoHomeAsync(homeCts.Token);

            VisionStatusText = "取料完成";
            VisionStatusColor = "#4CAF50";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "手動取料異常");
            VisionStatusText = "取料異常";
            VisionStatusColor = "#F44336";
        }
        finally
        {
            _isVisionBusy = false;
        }
    }

    /// <summary>
    /// 校正 0°：移動到拍照位 → 拍照 → 記錄基準像素
    /// </summary>
    private async void Calibrate0Async()
    {
        if (_visionService == null || _robotStation == null) return;
        if (!_visionService.IsConnected || !_robotStation.IsConnected) return;
        _isVisionBusy = true;

        try
        {
            // 1. 手臂到拍照位
            VisionStatusText = "移動到拍照位...";
            VisionStatusColor = "#FF9800";

            using var moveCts = new CancellationTokenSource(30000);
            var goResult = await _robotStation.GoToVisionAsync(moveCts.Token);
            if (!goResult.Success)
            {
                VisionStatusText = "移動失敗";
                VisionStatusColor = "#F44336";
                return;
            }

            // 2. 拍照記錄 0° 基準像素
            VisionStatusText = "校正 0° 拍照中...";
            var result = await _visionService.Calibrate0Async();

            if (result == null || !result.Ok)
            {
                VisionStatusText = "校正 0° 失敗";
                VisionStatusColor = "#F44336";
                CalibrationStatus = "校正失敗";
                return;
            }

            VisionDeltaX = result.DeltaX.ToString("F1");
            VisionDeltaY = result.DeltaY.ToString("F1");
            VisionDeltaU = result.DeltaU.ToString("F3");
            CalibrationStatus = "0° 已記錄，請執行 90° 校正";
            VisionStatusText = "校正 0° 完成";
            VisionStatusColor = "#4CAF50";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "校正 0° 異常");
            VisionStatusText = "校正 0° 異常";
            VisionStatusColor = "#F44336";
        }
        finally
        {
            _isVisionBusy = false;
        }
    }

    /// <summary>
    /// 校正 90°：移動到拍照位 → 拍照 → 計算 mmPerPixel
    /// </summary>
    private async void Calibrate90Async()
    {
        if (_visionService == null || _robotStation == null) return;
        if (!_visionService.IsConnected || !_robotStation.IsConnected) return;
        _isVisionBusy = true;

        try
        {
            // 1. 手臂到拍照位
            VisionStatusText = "移動到拍照位...";
            VisionStatusColor = "#FF9800";

            using var moveCts = new CancellationTokenSource(30000);
            var goResult = await _robotStation.GoToVisionAsync(moveCts.Token);
            if (!goResult.Success)
            {
                VisionStatusText = "移動失敗";
                VisionStatusColor = "#F44336";
                return;
            }

            // 2. 拍照並計算 90° 校正
            VisionStatusText = "校正 90° 拍照中...";
            var (success, message) = await _visionService.Calibrate90Async();

            if (!success)
            {
                VisionStatusText = $"校正 90° 失敗: {message}";
                VisionStatusColor = "#F44336";
                CalibrationStatus = "校正失敗";
                return;
            }

            CalibrationStatus = "已校正";
            VisionStatusText = $"校正完成: {message}";
            VisionStatusColor = "#4CAF50";
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "校正 90° 異常");
            VisionStatusText = "校正 90° 異常";
            VisionStatusColor = "#F44336";
        }
        finally
        {
            _isVisionBusy = false;
        }
    }

    /// <summary>
    /// 載入 LabVIEW 存檔的比對結果照片
    /// </summary>
    private void LoadVisionResultImage(string? imagePath)
    {
        try
        {
            if (string.IsNullOrEmpty(imagePath) || !File.Exists(imagePath))
            {
                VisionResultImage = null;
                return;
            }

            System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.UriSource = new Uri(imagePath, UriKind.Absolute);
                bitmap.EndInit();
                bitmap.Freeze();
                VisionResultImage = bitmap;
            });
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "載入視覺結果圖片失敗: {Path}", imagePath);
            VisionResultImage = null;
        }
    }

    // 日誌屬性
    public ObservableCollection<LogEntry> RecentLogMessages { get; } = new();

    private void InitializeData()
    {
        RecentLogMessages.Add(new LogEntry { Message = "系統啟動完成", Timestamp = DateTime.Now.AddMinutes(-5) });
        RecentLogMessages.Add(new LogEntry { Message = "等待設備連接", Timestamp = DateTime.Now.AddMinutes(-3) });
        RecentLogMessages.Add(new LogEntry { Message = "系統準備就緒", Timestamp = DateTime.Now.AddMinutes(-1) });
    }

    private async void ConnectDevicesAsync()
    {
        if (_deviceManagementUseCase == null)
        {
            _logger?.LogWarning("DeviceManagementUseCase 未註入，無法連接設備");
            return;
        }

        try
        {
            _logger?.LogInformation("開始從 Dashboard 連接設備...");
            var result = await _deviceManagementUseCase.ConnectAllDevicesAsync();

            if (result.IsSuccess)
            {
                _isConnected = true;
                _logger?.LogInformation("設備連接成功");
            }
            else
            {
                _isConnected = false;
                _logger?.LogError($"設備連接失敗: {result.Message}");
            }

            OnPropertyChanged(nameof(EpsonRobotStatus));
            OnPropertyChanged(nameof(EpsonRobotStatusColor));
        }
        catch (Exception ex)
        {
            _isConnected = false;
            _logger?.LogError(ex, "連接設備時發生異常");
            OnPropertyChanged(nameof(EpsonRobotStatus));
            OnPropertyChanged(nameof(EpsonRobotStatusColor));
        }
    }

    private void StartWorkflow()
    {
        ToggleAutoRun();
    }

    private void OpenManualControl()
    {
        // 打開手動控制邏輯
    }

    private void OpenSettings()
    {
        // 打開設定邏輯
    }

    private void ViewAllLogs()
    {
        // 查看全部日誌邏輯
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public class LogEntry
{
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}
