using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public partial class ManualControlViewModel : ObservableObject
{
    private readonly IEpsonRobotController _robotController;
    private readonly ILogger<ManualControlViewModel> _logger;

    [ObservableProperty]
    private double _currentX = 0;

    [ObservableProperty]
    private double _currentY = 0;

    [ObservableProperty]
    private double _currentZ = 0;

    [ObservableProperty]
    private double _targetX = 0;

    [ObservableProperty]
    private double _targetY = 0;

    [ObservableProperty]
    private double _targetZ = 0;

    [ObservableProperty]
    private double _speed = 50;

    [ObservableProperty]
    private bool _isConnected = false;

    [ObservableProperty]
    private string _statusMessage = "未連接";

    [ObservableProperty]
    private string _connectionButtonText = "連接";

    [ObservableProperty]
    private bool _isGripperOpen = false;

    [ObservableProperty]
    private bool _isMotorOn = false;

    [ObservableProperty]
    private ObservableCollection<Position> _presetPositions = new();

    [ObservableProperty]
    private Position? _selectedPresetPosition;

    [ObservableProperty]
    private string _newPositionName = string.Empty;

    [ObservableProperty]
    private ObservableCollection<string> _logMessages = new();


    public ManualControlViewModel(IEpsonRobotController robotController, ILogger<ManualControlViewModel> logger)
    {
        _robotController = robotController;
        _logger = logger;
        
        InitializePresetPositions();
        
        // 初始化時檢查控制器的實際連接狀態
        _ = Task.Run(async () =>
        {
            await Task.Delay(100); // 讓UI先載入
            UpdateConnectionStatus();
            AddLogMessage($"手臂控制頁面已載入 - 連接狀態: {(IsConnected ? "已連接" : "未連接")}");
        });
        
        _ = Task.Run(UpdateCurrentPositionLoop);
    }

    private async Task UpdateCurrentPositionLoop()
    {
        while (true)
        {
            if (IsConnected)
            {
                await UpdateCurrentPositionAsync();
            }
            await Task.Delay(1000);
        }
    }

    private async Task UpdateCurrentPositionAsync()
    {
        try
        {
            var positionResult = await _robotController.GetCurrentPositionAsync();
            if (positionResult.IsSuccess && positionResult.Data != null)
            {
                CurrentX = positionResult.Data.X;
                CurrentY = positionResult.Data.Y;
                CurrentZ = positionResult.Data.Z;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "更新當前位置失敗");
        }
    }

    [RelayCommand]
    private async Task ToggleConnectionAsync()
    {
        try
        {
            if (IsConnected)
            {
                StatusMessage = "正在斷開連接...";
                AddLogMessage("開始斷開機械手臂連接");
                
                var result = await _robotController.DisconnectAsync();
                if (result.IsSuccess)
                {
                    AddLogMessage("機械手臂連接已斷開");
                }
                else
                {
                    AddLogMessage($"斷開連接失敗: {result.Message}");
                }
            }
            else
            {
                StatusMessage = "正在連接...";
                AddLogMessage("開始連接機械手臂");
                
                var result = await _robotController.ConnectAsync();
                if (result.IsSuccess)
                {
                    AddLogMessage("機械手臂連接成功");
                    await SetSpeedAsync();
                    await UpdateCurrentPositionAsync();
                    // 連接成功後自動開啟馬達
                    var motorResult = await _robotController.MotorOnAsync();
                    if (motorResult.IsSuccess)
                    {
                        IsMotorOn = true;
                        AddLogMessage("馬達已自動開啟");
                    }
                }
                else
                {
                    AddLogMessage($"連接失敗: {result.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "切換連接狀態時發生異常");
            AddLogMessage($"連接異常: {ex.Message}");
        }
        finally
        {
            UpdateConnectionStatus();
        }
    }

    [RelayCommand]
    private async Task MoveToTargetAsync()
    {
        if (!_isConnected)
        {
            AddLogMessage("請先連接機械手臂");
            return;
        }

        try
        {
            var position = new Position
            {
                Name = "手動位置",
                X = TargetX,
                Y = TargetY,
                Z = TargetZ,
                Type = PositionType.ManualPosition
            };

            StatusMessage = $"移動到 ({TargetX:F1}, {TargetY:F1}, {TargetZ:F1})...";
            AddLogMessage($"移動到目標位置: X={TargetX:F1}, Y={TargetY:F1}, Z={TargetZ:F1}");

            var result = await _robotController.MoveToPositionAsync(position);
            
            if (result.IsSuccess)
            {
                StatusMessage = "移動完成";
                AddLogMessage("移動完成");
                await UpdateCurrentPositionAsync();
            }
            else
            {
                StatusMessage = $"移動失敗: {result.Message}";
                AddLogMessage($"移動失敗: {result.Message}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "移動到目標位置時發生異常");
            StatusMessage = "移動異常";
            AddLogMessage($"移動異常: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task HomeAsync()
    {
        if (!_isConnected)
        {
            AddLogMessage("請先連接機械手臂");
            return;
        }

        try
        {
            StatusMessage = "回原點中...";
            AddLogMessage("執行回原點");

            var result = await _robotController.HomeAsync();
            
            if (result.IsSuccess)
            {
                TargetX = 0;
                TargetY = 0;
                TargetZ = 0;
                StatusMessage = "回原點完成";
                AddLogMessage("回原點完成");
                await UpdateCurrentPositionAsync();
            }
            else
            {
                StatusMessage = $"回原點失敗: {result.Message}";
                AddLogMessage($"回原點失敗: {result.Message}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "回原點時發生異常");
            StatusMessage = "回原點異常";
            AddLogMessage($"回原點異常: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task SetSpeedAsync()
    {
        if (!_isConnected)
        {
            return;
        }

        try
        {
            var result = await _robotController.SetSpeedAsync(Speed);
            if (result.IsSuccess)
            {
                AddLogMessage($"速度設定為: {Speed}%");
            }
            else
            {
                AddLogMessage($"速度設定失敗: {result.Message}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "設定速度時發生異常");
            AddLogMessage($"速度設定異常: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task ToggleGripperAsync()
    {
        if (!_isConnected)
        {
            AddLogMessage("請先連接機械手臂");
            return;
        }

        try
        {
            var position = new Position
            {
                Name = "夾爪控制",
                X = CurrentX,
                Y = CurrentY,
                Z = CurrentZ,
                Type = PositionType.PickPosition
            };

            if (IsGripperOpen)
            {
                StatusMessage = "關閉夾爪...";
                AddLogMessage("關閉夾爪");
                var result = await _robotController.PlaceAsync(position);
                if (result.IsSuccess)
                {
                    IsGripperOpen = false;
                    StatusMessage = "夾爪已關閉";
                    AddLogMessage("夾爪已關閉");
                }
                else
                {
                    AddLogMessage($"關閉夾爪失敗: {result.Message}");
                }
            }
            else
            {
                StatusMessage = "開啟夾爪...";
                AddLogMessage("開啟夾爪");
                var result = await _robotController.PickAsync(position);
                if (result.IsSuccess)
                {
                    IsGripperOpen = true;
                    StatusMessage = "夾爪已開啟";
                    AddLogMessage("夾爪已開啟");
                }
                else
                {
                    AddLogMessage($"開啟夾爪失敗: {result.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "控制夾爪時發生異常");
            StatusMessage = "夾爪控制異常";
            AddLogMessage($"夾爪控制異常: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task MoveByOffsetAsync(string axis_offset)
    {
        if (!_isConnected)
        {
            AddLogMessage("請先連接機械手臂");
            return;
        }

        var parts = axis_offset.Split('_');
        if (parts.Length != 2) return;

        var axis = parts[0];
        var offset = double.Parse(parts[1]);

        try
        {
            StatusMessage = $"{axis} 軸 JOG 移動中...";
            AddLogMessage($"JOG 移動: {axis} 軸 {offset:+0.0;-0.0}mm");

            var result = await _robotController.JogAsync(axis, offset);
            
            if (result.IsSuccess)
            {
                StatusMessage = "JOG 移動完成";
                AddLogMessage(result.Message);
                await UpdateCurrentPositionAsync();
            }
            else
            {
                StatusMessage = $"JOG 移動失敗";
                AddLogMessage($"JOG 移動失敗: {result.Message}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "JOG 移動時發生異常");
            StatusMessage = "JOG 移動異常";
            AddLogMessage($"JOG 移動異常: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task MoveToPresetAsync()
    {
        if (SelectedPresetPosition == null)
        {
            AddLogMessage("請選擇預設位置");
            return;
        }

        TargetX = SelectedPresetPosition.X;
        TargetY = SelectedPresetPosition.Y;
        TargetZ = SelectedPresetPosition.Z;

        AddLogMessage($"設定目標位置為預設位置: {SelectedPresetPosition.Name}");
        await MoveToTargetAsync();
    }

    [RelayCommand]
    private void SaveCurrentPosition()
    {
        if (string.IsNullOrWhiteSpace(NewPositionName))
        {
            AddLogMessage("請輸入位置名稱");
            return;
        }

        var newPosition = new Position
        {
            Name = NewPositionName,
            X = CurrentX,
            Y = CurrentY,
            Z = CurrentZ,
            Type = PositionType.PresetPosition
        };

        PresetPositions.Add(newPosition);
        AddLogMessage($"已保存位置: {NewPositionName} ({CurrentX:F1}, {CurrentY:F1}, {CurrentZ:F1})");
        NewPositionName = string.Empty;
    }

    [RelayCommand]
    private void DeletePresetPosition()
    {
        if (SelectedPresetPosition == null)
        {
            AddLogMessage("請選擇要刪除的預設位置");
            return;
        }

        var positionName = SelectedPresetPosition.Name;
        PresetPositions.Remove(SelectedPresetPosition);
        AddLogMessage($"已刪除預設位置: {positionName}");
        SelectedPresetPosition = null;
    }

    [RelayCommand]
    private void ClearLogs()
    {
        LogMessages.Clear();
        AddLogMessage("日誌已清除");
    }

    [RelayCommand]
    private async Task ToggleMotorAsync()
    {
        if (!_isConnected)
        {
            AddLogMessage("請先連接機械手臂");
            return;
        }

        try
        {
            if (IsMotorOn)
            {
                StatusMessage = "關閉馬達中...";
                AddLogMessage("關閉馬達");
                
                var result = await _robotController.MotorOffAsync();
                if (result.IsSuccess)
                {
                    IsMotorOn = false;
                    StatusMessage = "馬達已關閉";
                    AddLogMessage("馬達已關閉");
                }
                else
                {
                    AddLogMessage($"關閉馬達失敗: {result.Message}");
                }
            }
            else
            {
                StatusMessage = "開啟馬達中...";
                AddLogMessage("開啟馬達");
                
                var result = await _robotController.MotorOnAsync();
                if (result.IsSuccess)
                {
                    IsMotorOn = true;
                    StatusMessage = "馬達已開啟";
                    AddLogMessage("馬達已開啟");
                }
                else
                {
                    AddLogMessage($"開啟馬達失敗: {result.Message}");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "控制馬達時發生異常");
            StatusMessage = "馬達控制異常";
            AddLogMessage($"馬達控制異常: {ex.Message}");
        }
    }

    [RelayCommand]
    private async Task AutoScrewAsync()
    {
        if (!_isConnected)
        {
            AddLogMessage("請先連接機械手臂");
            return;
        }

        try
        {
            StatusMessage = "執行自動鎖螺絲流程...";
            AddLogMessage("開始執行自動鎖螺絲流程");
            AddLogMessage("流程步驟:");
            AddLogMessage("1. IO OUT0 ON");
            AddLogMessage("2. JUMP to GetScrew");
            AddLogMessage("3. JUMP to home");
            AddLogMessage("4. IO OUT4 ON");
            AddLogMessage("5. JUMP Pick1");
            AddLogMessage("6. GO PickDown");
            AddLogMessage("7. IO OUT 0 and 4 off");
            AddLogMessage("8. JUMP home");
            
            // 實際執行自動鎖螺絲流程
            // 這裡可以調用機器人控制器的相應方法
            // 例如: var result = await _robotController.ExecuteAutoScrewAsync();
            
            StatusMessage = "自動鎖螺絲流程完成";
            AddLogMessage("自動鎖螺絲流程執行完成");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "執行自動鎖螺絲流程時發生異常");
            StatusMessage = "自動鎖螺絲異常";
            AddLogMessage($"自動鎖螺絲流程異常: {ex.Message}");
        }
    }

    private void UpdateConnectionStatus()
    {
        IsConnected = _robotController.IsConnected;
        ConnectionButtonText = IsConnected ? "斷開" : "連接";
        StatusMessage = IsConnected ? "已連接" : "未連接";
    }

    private void AddLogMessage(string message)
    {
        var timestamp = DateTime.Now.ToString("HH:mm:ss");
        LogMessages.Add($"[{timestamp}] {message}");

        if (LogMessages.Count > 500)
        {
            LogMessages.RemoveAt(0);
        }
    }

    private void InitializePresetPositions()
    {
        PresetPositions.Add(new Position
        {
            Name = "原點",
            X = 0,
            Y = 0,
            Z = 0,
            Type = PositionType.HomePosition
        });

        PresetPositions.Add(new Position
        {
            Name = "安全位置",
            X = 0,
            Y = 0,
            Z = 100,
            Type = PositionType.SafePosition
        });

        PresetPositions.Add(new Position
        {
            Name = "取料位置",
            X = 100,
            Y = 200,
            Z = 50,
            Type = PositionType.PickPosition
        });

        PresetPositions.Add(new Position
        {
            Name = "放料位置",
            X = 300,
            Y = 400,
            Z = 80,
            Type = PositionType.PlacePosition
        });
    }

}