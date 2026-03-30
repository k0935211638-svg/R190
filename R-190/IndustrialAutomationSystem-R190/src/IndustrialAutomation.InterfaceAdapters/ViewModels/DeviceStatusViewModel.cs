using System;
using CommunityToolkit.Mvvm.ComponentModel;
using IndustrialAutomation.Domain.Entities;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public partial class DeviceStatusViewModel : ObservableObject
{
    [ObservableProperty]
    private string _deviceName = string.Empty;

    [ObservableProperty]
    private string _deviceType = string.Empty;

    [ObservableProperty]
    private bool _isConnected = false;

    [ObservableProperty]
    private bool _isReady = false;

    [ObservableProperty]
    private bool _hasError = false;

    [ObservableProperty]
    private string _errorMessage = string.Empty;

    [ObservableProperty]
    private DateTime _lastUpdateTime;

    [ObservableProperty]
    private string _statusText = "未知";

    [ObservableProperty]
    private string _statusColor = "Gray";

    public static DeviceStatusViewModel FromDeviceStatus(DeviceStatus deviceStatus)
    {
        var viewModel = new DeviceStatusViewModel
        {
            DeviceName = deviceStatus.DeviceName,
            DeviceType = deviceStatus.DeviceType.ToString(),
            IsConnected = deviceStatus.IsConnected,
            IsReady = deviceStatus.IsReady,
            HasError = deviceStatus.HasError,
            ErrorMessage = deviceStatus.ErrorMessage,
            LastUpdateTime = deviceStatus.LastUpdateTime
        };

        viewModel.UpdateStatusDisplay();
        return viewModel;
    }

    private void UpdateStatusDisplay()
    {
        if (HasError)
        {
            StatusText = "錯誤";
            StatusColor = "Red";
        }
        else if (IsConnected && IsReady)
        {
            StatusText = "就緒";
            StatusColor = "Green";
        }
        else if (IsConnected)
        {
            StatusText = "已連接";
            StatusColor = "Orange";
        }
        else
        {
            StatusText = "未連接";
            StatusColor = "Gray";
        }
    }

    partial void OnIsConnectedChanged(bool value)
    {
        UpdateStatusDisplay();
    }

    partial void OnIsReadyChanged(bool value)
    {
        UpdateStatusDisplay();
    }

    partial void OnHasErrorChanged(bool value)
    {
        UpdateStatusDisplay();
    }
}