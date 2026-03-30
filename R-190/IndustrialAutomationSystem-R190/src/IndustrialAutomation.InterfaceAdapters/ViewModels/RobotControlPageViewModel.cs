using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using IndustrialAutomation.Application.Services;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.InterfaceAdapters.Commands;
using IndustrialAutomation.Infrastructure.Controllers;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public class RobotControlPageViewModel : INotifyPropertyChanged
{
    private readonly RobotConnectionService _connectionService;
    private readonly IoControlPageViewModel _ioControlPageViewModel;
    private readonly ILogger<RobotControlPageViewModel> _logger;
    private readonly NavigationViewModel? _navigationViewModel;
    private double _currentX = 0.0;
    private double _currentY = 0.0;
    private double _currentZ = 0.0;
    private double _currentU = 0.0;
    private double _currentV = 0.0;
    private double _currentW = 0.0;
    private string _currentHand = "-";
    private double _targetX = 0.0;
    private double _targetY = 0.0;
    private double _targetZ = 0.0;
    private double _speed = 50.0;
    private bool _isMotorOn = false;
    private bool _isGripperOpen = false;
    private string _newPositionName = string.Empty;
    private Position? _selectedPresetPosition;
    private double _jogDistance = 5.0;
    private double _jogDistanceX = 1.0;
    private double _jogDistanceY = 1.0;
    private double _jogDistanceZ = 1.0;
    private double _jogDistanceU = 1.0;
    private double _jogDistanceV = 1.0;
    private double _jogDistanceW = 1.0;
    private bool _isAutoRunning = false;
    private bool _isAutoPaused = false;
    private CancellationTokenSource? _autoRunCancellationTokenSource;
    private string _selectedMoveMode = "GO";

    public RobotControlPageViewModel(
        RobotConnectionService connectionService,
        IoControlPageViewModel ioControlPageViewModel,
        ILogger<RobotControlPageViewModel> logger,
        NavigationViewModel? navigationViewModel = null)
    {
        _connectionService = connectionService;
        _ioControlPageViewModel = ioControlPageViewModel;
        _logger = logger;
        _navigationViewModel = navigationViewModel;

        // 監聽連接狀態變化
        _connectionService.PropertyChanged += OnConnectionStatusChanged;

        // 初始化命令
        ToggleConnectionCommand = new RelayCommand<object>(_ => ToggleConnectionAsync());
        MoveToTargetCommand = new RelayCommand<object>(_ => MoveToTargetAsync(), _ => IsConnected);
        JogCommand = new RelayCommand<string>(parameter => ExecuteJogAsync(parameter), _ => IsConnected);
        SetJogDistanceCommand = new RelayCommand<string>(SetJogDistance);
        SetSpeedCommand = new RelayCommand<object>(_ => SetSpeed());
        HomeCommand = new RelayCommand<object>(_ => HomeAsync(), _ => IsConnected);
        ToggleMotorCommand = new RelayCommand<object>(_ => ToggleMotorAsync(), _ => IsConnected);
        ToggleGripperCommand = new RelayCommand<object>(_ => ToggleGripper());
        EmergencyStopCommand = new RelayCommand<object>(_ => EmergencyStop());
        SaveCurrentPositionCommand = new RelayCommand<object>(_ => SaveCurrentPosition());
        RefreshCurrentPositionCommand = new RelayCommand<object>(_ => RefreshCurrentPositionAsync(), _ => IsConnected);
        MoveToPresetCommand = new RelayCommand<object>(_ => MoveToPresetAsync(), _ => IsConnected);
        DeletePresetPositionCommand = new RelayCommand<object>(_ => DeletePresetPosition());
        ExportPositionsCommand = new RelayCommand<object>(_ => ExportPositions());
        ImportPositionsCommand = new RelayCommand<object>(_ => ImportPositions());
        ClearLogsCommand = new RelayCommand<object>(_ => ClearLogs());
        StartAutoRunCommand = new RelayCommand<object>(_ => StartAutoRunAsync(), _ => !IsAutoRunning);
        PauseAutoRunCommand = new RelayCommand<object>(_ => PauseAutoRunAsync(), _ => IsAutoRunning);

        // 點位同步命令
        LoadPointsFromRc70Command = new RelayCommand<object>(_ => LoadPointsFromRc70Async(), _ => IsConnected);
        TeachSelectedPointCommand = new RelayCommand<object>(_ => TeachSelectedPointAsync(), _ => IsConnected && SelectedPresetPosition != null);
        SavePointsToRc70Command = new RelayCommand<object>(_ => SavePointsToRc70Async(), _ => IsConnected && HasModifiedPoints);
        MoveToSelectedPointCommand = new RelayCommand<object>(_ => MoveToSelectedPointAsync(), _ => IsConnected && SelectedPresetPosition != null);

        // 初始化預設位置
        InitializePresetPositions();

        AddLogMessage("手臂控制頁面已載入");

        // 啟動位置更新循環
        _ = Task.Run(UpdateCurrentPositionLoop);
    }

    private void OnConnectionStatusChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(RobotConnectionService.IsConnected))
        {
            OnPropertyChanged(nameof(IsConnected));
            OnPropertyChanged(nameof(ConnectionStatus));
        }
    }

    private async Task UpdateCurrentPositionLoop()
    {
        while (true)
        {
            try
            {
                // 如果正在執行自動流程，跳過位置讀取以避免干擾雷射檢平
                if (IsConnected && !_connectionService.IsExecutingAutoProcess)
                {
                    try
                    {
                        var position = await _connectionService.GetCurrentPositionAsync();
                        if (position != null)
                        {
                            if (Math.Abs(CurrentX - position.X) > 0.01 ||
                                Math.Abs(CurrentY - position.Y) > 0.01 ||
                                Math.Abs(CurrentZ - position.Z) > 0.01 ||
                                Math.Abs(CurrentU - position.U) > 0.01 ||
                                Math.Abs(CurrentV - position.V) > 0.01 ||
                                Math.Abs(CurrentW - position.W) > 0.01)
                            {
                                // Hand 從 Get_Point 回應直接取得（不再另外呼叫 Get_Hand）
                            string handStr = position.Hand == 2 ? "L" : "R";

                            if (System.Windows.Application.Current?.Dispatcher != null)
                                {
                                    await System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
                                    {
                                        CurrentX = position.X;
                                        CurrentY = position.Y;
                                        CurrentZ = position.Z;
                                        CurrentU = position.U;
                                        CurrentV = position.V;
                                        CurrentW = position.W;
                                        if (CurrentHand != handStr)
                                            CurrentHand = handStr;
                                    });
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning($"讀取位置失敗: {ex.Message}");
                    }
                }

                await Task.Delay(200); // 每200ms更新一次
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "位置更新循環錯誤");
                await Task.Delay(1000);
            }
        }
    }

    // 屬性
    public bool IsConnected => _connectionService.IsConnected;
    public string ConnectionStatus => _connectionService.ConnectionStatus;

    public double CurrentX
    {
        get => _currentX;
        set
        {
            _currentX = value;
            OnPropertyChanged();
        }
    }

    public double CurrentY
    {
        get => _currentY;
        set
        {
            _currentY = value;
            OnPropertyChanged();
        }
    }

    public double CurrentZ
    {
        get => _currentZ;
        set
        {
            _currentZ = value;
            OnPropertyChanged();
        }
    }

    public double CurrentU
    {
        get => _currentU;
        set
        {
            _currentU = value;
            OnPropertyChanged();
        }
    }

    public double CurrentV
    {
        get => _currentV;
        set
        {
            _currentV = value;
            OnPropertyChanged();
        }
    }

    public double CurrentW
    {
        get => _currentW;
        set
        {
            _currentW = value;
            OnPropertyChanged();
        }
    }

    public string CurrentHand
    {
        get => _currentHand;
        set
        {
            if (_currentHand != value)
            {
                _currentHand = value;
                OnPropertyChanged();
            }
        }
    }

    public double TargetX
    {
        get => _targetX;
        set
        {
            _targetX = value;
            OnPropertyChanged();
        }
    }

    public double TargetY
    {
        get => _targetY;
        set
        {
            _targetY = value;
            OnPropertyChanged();
        }
    }

    public double TargetZ
    {
        get => _targetZ;
        set
        {
            _targetZ = value;
            OnPropertyChanged();
        }
    }

    public double Speed
    {
        get => _speed;
        set
        {
            _speed = value;
            OnPropertyChanged();
        }
    }

    public bool IsMotorOn
    {
        get => _isMotorOn;
        set
        {
            _isMotorOn = value;
            OnPropertyChanged();
        }
    }

    public bool IsGripperOpen
    {
        get => _isGripperOpen;
        set
        {
            _isGripperOpen = value;
            OnPropertyChanged();
        }
    }

    public string NewPositionName
    {
        get => _newPositionName;
        set
        {
            _newPositionName = value;
            OnPropertyChanged();
        }
    }

    public Position? SelectedPresetPosition
    {
        get => _selectedPresetPosition;
        set
        {
            _selectedPresetPosition = value;
            OnPropertyChanged();
        }
    }

    public double JogDistance
    {
        get => _jogDistance;
        set
        {
            _jogDistance = value;
            OnPropertyChanged();
        }
    }

    public double JogDistanceX
    {
        get => _jogDistanceX;
        set
        {
            _jogDistanceX = value;
            OnPropertyChanged();
        }
    }

    public double JogDistanceY
    {
        get => _jogDistanceY;
        set
        {
            _jogDistanceY = value;
            OnPropertyChanged();
        }
    }

    public double JogDistanceZ
    {
        get => _jogDistanceZ;
        set
        {
            _jogDistanceZ = value;
            OnPropertyChanged();
        }
    }

    public double JogDistanceU
    {
        get => _jogDistanceU;
        set
        {
            _jogDistanceU = value;
            OnPropertyChanged();
        }
    }

    public double JogDistanceV
    {
        get => _jogDistanceV;
        set
        {
            _jogDistanceV = value;
            OnPropertyChanged();
        }
    }

    public double JogDistanceW
    {
        get => _jogDistanceW;
        set
        {
            _jogDistanceW = value;
            OnPropertyChanged();
        }
    }

    public bool IsAutoRunning
    {
        get => _isAutoRunning;
        set
        {
            _isAutoRunning = value;
            OnPropertyChanged();
        }
    }

    public bool IsAutoPaused
    {
        get => _isAutoPaused;
        set
        {
            _isAutoPaused = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<Position> PresetPositions { get; } = new();
    public ObservableCollection<string> LogMessages { get; } = new();

    /// <summary>
    /// 移動模式選項（GO = 直線移動, JUMP = 門型移動）
    /// </summary>
    public List<string> MoveModes { get; } = new() { "GO", "JUMP" };

    public string SelectedMoveMode
    {
        get => _selectedMoveMode;
        set
        {
            _selectedMoveMode = value;
            OnPropertyChanged();
        }
    }

    // 命令
    public ICommand ToggleConnectionCommand { get; }
    public ICommand MoveToTargetCommand { get; }
    public ICommand JogCommand { get; }
    public ICommand SetJogDistanceCommand { get; }
    public ICommand SetSpeedCommand { get; }
    public ICommand HomeCommand { get; }
    public ICommand ToggleMotorCommand { get; }
    public ICommand ToggleGripperCommand { get; }
    public ICommand EmergencyStopCommand { get; }
    public ICommand SaveCurrentPositionCommand { get; }
    public ICommand RefreshCurrentPositionCommand { get; }
    public ICommand MoveToPresetCommand { get; }
    public ICommand DeletePresetPositionCommand { get; }
    public ICommand ExportPositionsCommand { get; }
    public ICommand ImportPositionsCommand { get; }
    public ICommand ClearLogsCommand { get; }
    public ICommand StartAutoRunCommand { get; }
    public ICommand PauseAutoRunCommand { get; }

    // ===== 點位同步命令 =====
    public ICommand LoadPointsFromRc70Command { get; }
    public ICommand TeachSelectedPointCommand { get; }
    public ICommand SavePointsToRc70Command { get; }
    public ICommand MoveToSelectedPointCommand { get; }

    // 追蹤已修改的點位
    private readonly HashSet<int> _modifiedPointNumbers = new();
    public bool HasModifiedPoints => _modifiedPointNumbers.Count > 0;

    private void InitializePresetPositions()
    {
        // 不再使用寫死的點位，改為從 RC70 讀取
        // 預設顯示空列表，連線後自動載入
        AddLogMessage("點位列表將在連線後從 RC70 載入");
    }

    /// <summary>
    /// 從 RC70 讀取所有點位
    /// </summary>
    private async void LoadPointsFromRc70Async()
    {
        if (!IsConnected)
        {
            AddLogMessage("請先連接機器人");
            return;
        }

        try
        {
            AddLogMessage("正在從 RC70 讀取點位...");

            // 使用 RC70PointDefinitions 逐點讀取（只讀已定義的編號，避免 error 7007）
            var rc70Points = new (int Number, string Label)[]
            {
                (0, "SafeR"), (1, "hoem"), (2, "test1"), (3, "test2"),
                (6, "CALIB"),
                (8, "Pickturn1"), (9, "Pick1"), (10, "PickDown1"),
                (11, "Pickturn2"), (12, "Pick2"), (13, "PickDown2"),
                (14, "Pickturn3"), (15, "Pick3"), (16, "PickDown3"),
                (17, "TEACH001"), (18, "TEACH2"),
                (20, "Check1"), (21, "Check2"), (22, "VisionCalib"),
                (24, "Pick1Laser1"), (25, "Pick1Laser2"),
                (26, "Pick2Laser1"), (27, "Pick2Laser2"),
                (28, "Pick3Laser1"), (29, "Pick3Laser2"),
                // 電池組裝點位
                (101, "Battery_Get"),
                (102, "Battery_Put"),
                (103, "Battery_Put_NG1"),
                (104, "Battery_Put_NG2"),
                (105, "Battery_Put_NG3"),
                (106, "Battery_Put_NG4"),
            };

            var loadedPoints = new List<Domain.Entities.Position>();
            int failCount = 0;

            foreach (var (number, label) in rc70Points)
            {
                var position = await _connectionService.GetPointFromRc70Async(number);
                if (position != null)
                {
                    position.Name = label;
                    loadedPoints.Add(position);
                }
                else
                {
                    failCount++;
                }
            }

            if (loadedPoints.Count > 0)
            {
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    PresetPositions.Clear();
                    _modifiedPointNumbers.Clear();

                    foreach (var point in loadedPoints)
                    {
                        PresetPositions.Add(point);
                    }

                    OnPropertyChanged(nameof(HasModifiedPoints));
                });

                AddLogMessage($"成功載入 {loadedPoints.Count} 個點位" + (failCount > 0 ? $"，失敗 {failCount} 個" : ""));
            }
            else
            {
                AddLogMessage("RC70 中沒有已定義的點位");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "從 RC70 讀取點位失敗");
            AddLogMessage($"讀取點位失敗: {ex.Message}");
        }
    }

    /// <summary>
    /// 教導選中的點位（將當前位置存入）
    /// </summary>
    private async void TeachSelectedPointAsync()
    {
        if (!IsConnected)
        {
            AddLogMessage("請先連接機器人");
            return;
        }

        if (SelectedPresetPosition == null)
        {
            AddLogMessage("請先選擇要校正的點位");
            return;
        }

        try
        {
            var pointNumber = SelectedPresetPosition.PointNumber;
            AddLogMessage($"正在校正點位 P{pointNumber}（存入當前位置）...");

            var newPosition = await _connectionService.TeachPointToRc70Async(pointNumber);

            if (newPosition != null)
            {
                System.Windows.Application.Current?.Dispatcher.Invoke(() =>
                {
                    // 更新列表中的點位
                    var index = PresetPositions.IndexOf(SelectedPresetPosition);
                    if (index >= 0)
                    {
                        newPosition.Name = SelectedPresetPosition.Name;
                        newPosition.Description = SelectedPresetPosition.Description;
                        PresetPositions[index] = newPosition;
                        SelectedPresetPosition = newPosition;
                    }

                    // 標記為已修改
                    _modifiedPointNumbers.Add(pointNumber);
                    OnPropertyChanged(nameof(HasModifiedPoints));
                });

                AddLogMessage($"✅ P{pointNumber} 校正完成: X={newPosition.X:F2}, Y={newPosition.Y:F2}, Z={newPosition.Z:F2}, U={newPosition.U:F2}, V={newPosition.V:F2}, W={newPosition.W:F2}");
            }
            else
            {
                AddLogMessage($"❌ P{pointNumber} 校正失敗");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "校正點位失敗");
            AddLogMessage($"校正點位錯誤: {ex.Message}");
        }
    }

    /// <summary>
    /// 將修改過的點位儲存到 RC70
    /// </summary>
    private async void SavePointsToRc70Async()
    {
        if (!IsConnected)
        {
            AddLogMessage("請先連接機器人");
            return;
        }

        if (_modifiedPointNumbers.Count == 0)
        {
            AddLogMessage("沒有需要儲存的點位");
            return;
        }

        try
        {
            AddLogMessage($"正在儲存 {_modifiedPointNumbers.Count} 個點位到 RC70...");

            int successCount = 0;
            int failCount = 0;

            foreach (var pointNumber in _modifiedPointNumbers.ToList())
            {
                var position = PresetPositions.FirstOrDefault(p => p.PointNumber == pointNumber);
                if (position != null)
                {
                    var success = await _connectionService.SetPointToRc70Async(position);
                    if (success)
                    {
                        successCount++;
                        AddLogMessage($"  P{pointNumber} 儲存成功");
                    }
                    else
                    {
                        failCount++;
                        AddLogMessage($"  P{pointNumber} 儲存失敗");
                    }
                }
            }

            if (failCount == 0)
            {
                _modifiedPointNumbers.Clear();
                OnPropertyChanged(nameof(HasModifiedPoints));
                AddLogMessage($"✅ 全部 {successCount} 個點位已儲存到 RC70");
            }
            else
            {
                AddLogMessage($"⚠️ 儲存完成: {successCount} 成功, {failCount} 失敗");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "儲存點位到 RC70 失敗");
            AddLogMessage($"儲存點位錯誤: {ex.Message}");
        }
    }

    /// <summary>
    /// 移動到選中的點位
    /// </summary>
    private async void MoveToSelectedPointAsync()
    {
        if (!IsConnected || SelectedPresetPosition == null) return;

        try
        {
            var pointNumber = SelectedPresetPosition.PointNumber;
            var mode = SelectedMoveMode ?? "GO";
            AddLogMessage($"[{mode}] 移動到點位 P{pointNumber}...");

            bool success;
            if (mode == "JUMP")
            {
                success = await _connectionService.JumpToPointAsync(pointNumber);
            }
            else
            {
                success = await _connectionService.MoveToPointAsync(pointNumber);
            }

            if (success)
            {
                AddLogMessage($"✅ [{mode}] 已移動到 P{pointNumber}");
            }
            else
            {
                AddLogMessage($"❌ [{mode}] 移動到 P{pointNumber} 失敗");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動到點位失敗");
            AddLogMessage($"移動錯誤: {ex.Message}");
        }
    }

    private async void ToggleConnectionAsync()
    {
        try
        {
            if (IsConnected)
            {
                await _connectionService.DisconnectAsync();
                AddLogMessage("機械手臂已斷開連接");
            }
            else
            {
                AddLogMessage("正在連接機械手臂...");
                var success = await _connectionService.ConnectAsync();
                if (success)
                {
                    AddLogMessage("機械手臂連接成功");

                    // 自動載入 RC70 點位
                    AddLogMessage("自動載入 RC70 點位...");
                    LoadPointsFromRc70Async();
                }
                else
                {
                    AddLogMessage("機械手臂連接失敗");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接切換失敗");
            AddLogMessage($"連接錯誤: {ex.Message}");
        }
    }

    private async void MoveToTargetAsync()
    {
        if (!IsConnected) return;

        try
        {
            AddLogMessage($"移動到目標: X={TargetX:F2}, Y={TargetY:F2}, Z={TargetZ:F2}");
            await _connectionService.MoveToPositionAsync(TargetX, TargetY, TargetZ);
            AddLogMessage("移動完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動失敗");
            AddLogMessage($"移動錯誤: {ex.Message}");
        }
    }

    private async void ExecuteJogAsync(string? parameter)
    {
        if (string.IsNullOrEmpty(parameter) || !IsConnected) return;

        try
        {
            var axis = parameter.Substring(0, 1).ToUpper();
            var direction = parameter.Length > 1 ? parameter.Substring(1, 1) : "+";

            double distance = 0;
            switch (axis)
            {
                case "X":
                    distance = direction == "+" ? JogDistanceX : -JogDistanceX;
                    break;
                case "Y":
                    distance = direction == "+" ? JogDistanceY : -JogDistanceY;
                    break;
                case "Z":
                    distance = direction == "+" ? JogDistanceZ : -JogDistanceZ;
                    break;
                case "U":
                    distance = direction == "+" ? JogDistanceU : -JogDistanceU;
                    break;
                case "V":
                    distance = direction == "+" ? JogDistanceV : -JogDistanceV;
                    break;
                case "W":
                    distance = direction == "+" ? JogDistanceW : -JogDistanceW;
                    break;
            }

            if (distance != 0)
            {
                string unit = (axis == "U" || axis == "V" || axis == "W") ? "deg" : "mm";

                // Debug: 顯示各軸的JOG Distance設定值
                if (axis == "U")
                {
                    _logger.LogInformation($"U軸JOG - JogDistanceU設定值: {JogDistanceU}, 實際distance: {distance}");
                }

                AddLogMessage($"JOG: {axis}{direction} {Math.Abs(distance):F1}{unit}");

                // 呼叫實際的JOG控制
                var success = await _connectionService.JogAxisAsync(axis, distance);
                if (!success)
                {
                    AddLogMessage($"JOG {axis}軸移動失敗");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "JOG移動失敗");
            AddLogMessage($"JOG錯誤: {ex.Message}");
        }
    }

    private void SetJogDistance(string? distanceStr)
    {
        if (string.IsNullOrEmpty(distanceStr)) return;

        if (double.TryParse(distanceStr, out var distance))
        {
            JogDistance = distance;
            AddLogMessage($"JOG距離設為: {distance}mm");
        }
    }

    private void SetSpeed()
    {
        AddLogMessage($"速度設定: {Speed:F0}%");
    }

    private async void HomeAsync()
    {
        if (!IsConnected) return;

        try
        {
            AddLogMessage("回原點中...");
            await _connectionService.HomeAsync();
            AddLogMessage("已回到原點");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "回原點失敗");
            AddLogMessage($"回原點錯誤: {ex.Message}");
        }
    }

    private async void ToggleMotorAsync()
    {
        if (!IsConnected) return;

        try
        {
            if (IsMotorOn)
            {
                await _connectionService.MotorOffAsync();
                IsMotorOn = false;
                AddLogMessage("馬達已關閉");
            }
            else
            {
                await _connectionService.MotorOnAsync();
                IsMotorOn = true;
                AddLogMessage("馬達已開啟");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "馬達切換失敗");
            AddLogMessage($"馬達錯誤: {ex.Message}");
        }
    }

    private async void ToggleGripper()
    {
        if (!IsConnected) return;

        IsGripperOpen = !IsGripperOpen;
        if (IsGripperOpen)
        {
            // 吸取：ON OUT00 (手臂吸嘴真空吸)
            await _connectionService.SetOutputAsync(0, true);
            AddLogMessage("吸嘴吸取 (OUT00=ON)");
        }
        else
        {
            // 釋放：OFF OUT00, ON OUT01 (手臂吸嘴真空破) 再關閉
            await _connectionService.SetOutputAsync(0, false);
            await _connectionService.SetOutputAsync(1, true);
            await Task.Delay(500);
            await _connectionService.SetOutputAsync(1, false);
            AddLogMessage("吸嘴釋放 (破真空)");
        }
    }

    private void EmergencyStop()
    {
        AddLogMessage("*** 緊急停止 ***");
        try
        {
            // _connectionService.EmergencyStopAsync();  // 如果RobotConnectionService有此方法則取消註解
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "緊急停止失敗");
        }
    }

    private void SaveCurrentPosition()
    {
        if (string.IsNullOrWhiteSpace(NewPositionName)) return;

        var newPosition = new Position
        {
            Name = NewPositionName,
            X = CurrentX,
            Y = CurrentY,
            Z = CurrentZ,
            U = CurrentU,
            V = CurrentV,
            W = CurrentW,
            Description = "使用者儲存"
        };

        PresetPositions.Add(newPosition);
        AddLogMessage($"位置已儲存: {NewPositionName}");
        NewPositionName = string.Empty;
    }

    private async void RefreshCurrentPositionAsync()
    {
        if (!IsConnected) return;

        try
        {
            var position = await _connectionService.GetCurrentPositionAsync();
            if (position != null)
            {
                CurrentX = position.X;
                CurrentY = position.Y;
                CurrentZ = position.Z;
                CurrentU = position.U;
                CurrentV = position.V;
                CurrentW = position.W;
                AddLogMessage("位置已更新");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取位置失敗");
            AddLogMessage($"讀取位置錯誤: {ex.Message}");
        }
    }

    private async void MoveToPresetAsync()
    {
        if (!IsConnected || SelectedPresetPosition == null) return;

        try
        {
            AddLogMessage($"移動到: {SelectedPresetPosition.Name}");
            await _connectionService.MoveToPositionAsync(
                SelectedPresetPosition.X,
                SelectedPresetPosition.Y,
                SelectedPresetPosition.Z);
            AddLogMessage("移動完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動到預設位置失敗");
            AddLogMessage($"移動錯誤: {ex.Message}");
        }
    }

    private void DeletePresetPosition()
    {
        if (SelectedPresetPosition != null)
        {
            AddLogMessage($"刪除位置: {SelectedPresetPosition.Name}");
            PresetPositions.Remove(SelectedPresetPosition);
        }
    }

    private void ExportPositions()
    {
        AddLogMessage("匯出位置（功能開發中）");
    }

    private void ImportPositions()
    {
        AddLogMessage("匯入位置（功能開發中）");
    }

    private void ClearLogs()
    {
        LogMessages.Clear();
        AddLogMessage("日誌已清除");
    }

    private async void StartAutoRunAsync()
    {
        // TODO: 24BJ8 自動運行流程待實作
        AddLogMessage("自動運行功能待實作");
    }

    // PLC IO 控制輔助方法 - 等待輸入訊號
    private async Task<bool> WaitForInputsAsync(int[] inputNumbers, bool expectedValue, int timeoutMs)
    {
        var startTime = DateTime.Now;

        while ((DateTime.Now - startTime).TotalMilliseconds < timeoutMs)
        {
            bool allInputsReady = true;

            foreach (var inputNumber in inputNumbers)
            {
                var currentValue = await _ioControlPageViewModel.GetInputAsync(inputNumber);
                if (currentValue != expectedValue)
                {
                    allInputsReady = false;
                    break;
                }
            }

            if (allInputsReady)
            {
                return true;
            }

            await Task.Delay(100);
        }

        return false;
    }

    private async void PauseAutoRunAsync()
    {
        try
        {
            if (_autoRunCancellationTokenSource != null)
            {
                _autoRunCancellationTokenSource.Cancel();
                AddLogMessage("=== 自動運行已停止 ===");
                IsAutoRunning = false;
                IsAutoPaused = false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "停止操作失敗");
            AddLogMessage($"停止錯誤: {ex.Message}");
        }
    }

    private void AddLogMessage(string message)
    {
        if (System.Windows.Application.Current?.Dispatcher != null)
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                LogMessages.Insert(0, $"[{DateTime.Now:HH:mm:ss}] {message}");
                if (LogMessages.Count > 100)
                {
                    LogMessages.RemoveAt(LogMessages.Count - 1);
                }
            });
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
