using System;
using System.Threading.Tasks;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

/// <summary>
/// 旋轉台手動控制 ViewModel
/// 提供 Servo ON/OFF、Home、絕對定位、JOG、停止等操作
/// </summary>
public partial class RotationTableViewModel : ObservableObject, IDisposable
{
    private readonly ILogger<RotationTableViewModel> _logger;
    private readonly IRotationTableService _rotationTable;
    private bool _disposed;

    [ObservableProperty]
    private bool _isServoOn;

    [ObservableProperty]
    private bool _isMoving;

    [ObservableProperty]
    private bool _hasError;

    [ObservableProperty]
    private double _currentPosition;

    [ObservableProperty]
    private string _statusText = "待機";

    // 手動操作參數
    [ObservableProperty]
    private double _targetPosition;

    [ObservableProperty]
    private double _moveSpeed = 10000;

    [ObservableProperty]
    private double _jogDistance = 100;

    [ObservableProperty]
    private double _jogSpeed = 5000;

    [ObservableProperty]
    private bool _isPolling;

    public RotationTableViewModel(
        ILogger<RotationTableViewModel> logger,
        IRotationTableService rotationTable)
    {
        _logger = logger;
        _rotationTable = rotationTable;

        // 訂閱事件
        _rotationTable.PositionChanged += OnPositionChanged;
        _rotationTable.ServoStateChanged += OnServoStateChanged;
        _rotationTable.MoveCompleted += OnMoveCompleted;
    }

    private void OnPositionChanged(double position)
    {
        System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
        {
            CurrentPosition = position;
        });
    }

    private void OnServoStateChanged(bool isOn)
    {
        System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
        {
            IsServoOn = isOn;
            StatusText = isOn ? "伺服啟用" : "伺服關閉";
        });
    }

    private void OnMoveCompleted()
    {
        System.Windows.Application.Current?.Dispatcher?.Invoke(() =>
        {
            IsMoving = false;
            StatusText = "移動完成";
        });
    }

    [RelayCommand]
    private async Task ServoOnAsync()
    {
        StatusText = "啟用伺服中...";
        var success = await _rotationTable.ServoOnAsync();
        if (success)
        {
            IsServoOn = true;
            StatusText = "伺服已啟用";
        }
        else
        {
            StatusText = "伺服啟用失敗";
        }
    }

    [RelayCommand]
    private async Task ServoOffAsync()
    {
        StatusText = "關閉伺服中...";
        var success = await _rotationTable.ServoOffAsync();
        if (success)
        {
            IsServoOn = false;
            StatusText = "伺服已關閉";
        }
        else
        {
            StatusText = "伺服關閉失敗";
        }
    }

    [RelayCommand]
    private async Task HomeAsync()
    {
        if (!IsServoOn)
        {
            StatusText = "請先啟用伺服";
            return;
        }

        StatusText = "原點復歸中...";
        IsMoving = true;

        var success = await _rotationTable.HomeAsync();
        if (success)
        {
            // 等待原點復歸完成
            var completed = await _rotationTable.WaitMoveCompleteAsync(0, 60000);
            IsMoving = false;
            StatusText = completed ? "原點復歸完成" : "原點復歸超時";
        }
        else
        {
            IsMoving = false;
            StatusText = "原點復歸失敗";
        }
    }

    [RelayCommand]
    private async Task MoveToTargetAsync()
    {
        if (!IsServoOn)
        {
            StatusText = "請先啟用伺服";
            return;
        }

        StatusText = $"移動到 {TargetPosition:F1}...";
        IsMoving = true;

        var success = await _rotationTable.MoveToPositionAsync(TargetPosition, MoveSpeed);
        if (success)
        {
            var completed = await _rotationTable.WaitMoveCompleteAsync(TargetPosition, 30000);
            IsMoving = false;
            StatusText = completed ? $"已到達 {TargetPosition:F1}" : "移動超時";
        }
        else
        {
            IsMoving = false;
            StatusText = "移動指令失敗";
        }
    }

    [RelayCommand]
    private async Task JogPositiveAsync()
    {
        if (!IsServoOn)
        {
            StatusText = "請先啟用伺服";
            return;
        }

        StatusText = $"JOG+ {JogDistance:F1}";
        IsMoving = true;
        var success = await _rotationTable.JogAsync(JogDistance, JogSpeed);
        if (!success)
        {
            IsMoving = false;
            StatusText = "JOG+ 失敗";
        }
    }

    [RelayCommand]
    private async Task JogNegativeAsync()
    {
        if (!IsServoOn)
        {
            StatusText = "請先啟用伺服";
            return;
        }

        StatusText = $"JOG- {JogDistance:F1}";
        IsMoving = true;
        var success = await _rotationTable.JogAsync(-JogDistance, JogSpeed);
        if (!success)
        {
            IsMoving = false;
            StatusText = "JOG- 失敗";
        }
    }

    [RelayCommand]
    private async Task StopAsync()
    {
        var success = await _rotationTable.StopAsync();
        IsMoving = false;
        StatusText = success ? "已停止" : "停止失敗";
    }

    [RelayCommand]
    private async Task ClearErrorAsync()
    {
        var success = await _rotationTable.ClearErrorAsync();
        if (success)
        {
            HasError = false;
            StatusText = "錯誤已清除";
        }
        else
        {
            StatusText = "清除錯誤失敗";
        }
    }

    [RelayCommand]
    private void StartPolling()
    {
        _rotationTable.StartPolling();
        IsPolling = true;
        StatusText = "即時監控中";
    }

    [RelayCommand]
    private async Task StopPollingAsync()
    {
        await _rotationTable.StopPollingAsync();
        IsPolling = false;
        StatusText = "監控已停止";
    }

    [RelayCommand]
    private async Task RefreshPositionAsync()
    {
        var position = await _rotationTable.GetPositionAsync();
        CurrentPosition = position;
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _rotationTable.PositionChanged -= OnPositionChanged;
            _rotationTable.ServoStateChanged -= OnServoStateChanged;
            _rotationTable.MoveCompleted -= OnMoveCompleted;
            _disposed = true;
        }
    }
}
