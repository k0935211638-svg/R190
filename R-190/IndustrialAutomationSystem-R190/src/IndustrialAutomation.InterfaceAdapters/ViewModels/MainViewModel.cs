using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.UseCases;
using IndustrialAutomation.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly WorkflowExecutionUseCase _workflowExecutionUseCase;
    private readonly DeviceManagementUseCase _deviceManagementUseCase;
    private readonly IWindowService _windowService;
    private readonly Microsoft.Extensions.Logging.ILogger<MainViewModel> _logger;

    private string _statusMessage = "系統就緒";
    private bool _isConnected = false;
    private bool _isWorkflowRunning = false;
    private ObservableCollection<DeviceStatus> _deviceStatuses = new();
    private ObservableCollection<string> _logMessages = new();
    private Workflow? _currentWorkflow;
    private bool _isSettingsVisible = false;
    private DeviceSettingsViewModel? _deviceSettingsViewModel;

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

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetField(ref _statusMessage, value);
    }

    public bool IsConnected
    {
        get => _isConnected;
        set => SetField(ref _isConnected, value);
    }

    public bool IsWorkflowRunning
    {
        get => _isWorkflowRunning;
        set => SetField(ref _isWorkflowRunning, value);
    }

    public ObservableCollection<DeviceStatus> DeviceStatuses
    {
        get => _deviceStatuses;
        set => SetField(ref _deviceStatuses, value);
    }

    public ObservableCollection<string> LogMessages
    {
        get => _logMessages;
        set => SetField(ref _logMessages, value);
    }

    public Workflow? CurrentWorkflow
    {
        get => _currentWorkflow;
        set => SetField(ref _currentWorkflow, value);
    }

    public bool IsSettingsVisible
    {
        get => _isSettingsVisible;
        set => SetField(ref _isSettingsVisible, value);
    }

    public DeviceSettingsViewModel? DeviceSettingsViewModel
    {
        get => _deviceSettingsViewModel;
        set => SetField(ref _deviceSettingsViewModel, value);
    }

    public MainViewModel(
        WorkflowExecutionUseCase workflowExecutionUseCase,
        DeviceManagementUseCase deviceManagementUseCase,
        DeviceSettingsViewModel deviceSettingsViewModel,
        IWindowService windowService,
        Microsoft.Extensions.Logging.ILogger<MainViewModel> logger)
    {
        _workflowExecutionUseCase = workflowExecutionUseCase;
        _deviceManagementUseCase = deviceManagementUseCase;
        _windowService = windowService;
        _logger = logger;
        _deviceSettingsViewModel = deviceSettingsViewModel;

        InitializeSampleWorkflow();
        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            if (DeviceSettingsViewModel != null)
            {
                await DeviceSettingsViewModel.LoadSettingsAsync();
                AddLogMessage("設定載入完成");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "初始化設定時發生異常");
            AddLogMessage($"初始化設定異常: {ex.Message}");
        }
    }

    private async Task ConnectDevicesAsync()
    {
        try
        {
            StatusMessage = "正在連接設備...";
            AddLogMessage("開始連接所有設備");

            var result = await _deviceManagementUseCase.ConnectAllDevicesAsync();

            if (result.IsSuccess)
            {
                IsConnected = true;
                StatusMessage = "設備連接成功";
                AddLogMessage("所有設備連接成功");
                await RefreshDeviceStatusAsync();
            }
            else
            {
                StatusMessage = $"設備連接失敗: {result.Message}";
                AddLogMessage($"設備連接失敗: {result.Message}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "連接設備時發生異常");
            StatusMessage = "連接設備異常";
            AddLogMessage($"連接設備異常: {ex.Message}");
        }
    }

    private async Task DisconnectDevicesAsync()
    {
        try
        {
            StatusMessage = "正在斷開設備...";
            AddLogMessage("開始斷開所有設備");

            var result = await _deviceManagementUseCase.DisconnectAllDevicesAsync();

            IsConnected = false;
            StatusMessage = "設備已斷開";
            AddLogMessage("所有設備已斷開");
            await RefreshDeviceStatusAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "斷開設備時發生異常");
            StatusMessage = "斷開設備異常";
            AddLogMessage($"斷開設備異常: {ex.Message}");
        }
    }

    private async Task StartWorkflowAsync()
    {
        if (CurrentWorkflow == null)
        {
            AddLogMessage("沒有可執行的工作流程");
            return;
        }

        try
        {
            IsWorkflowRunning = true;
            StatusMessage = "工作流程執行中...";
            AddLogMessage($"開始執行工作流程: {CurrentWorkflow.Name}");

            var result = await _workflowExecutionUseCase.ExecuteWorkflowAsync(CurrentWorkflow);

            if (result.IsSuccess)
            {
                StatusMessage = "工作流程執行完成";
                AddLogMessage("工作流程執行成功");
            }
            else
            {
                StatusMessage = $"工作流程執行失敗: {result.Message}";
                AddLogMessage($"工作流程執行失敗: {result.Message}");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "執行工作流程時發生異常");
            StatusMessage = "工作流程執行異常";
            AddLogMessage($"工作流程執行異常: {ex.Message}");
        }
        finally
        {
            IsWorkflowRunning = false;
        }
    }

    private async Task RefreshDeviceStatusAsync()
    {
        try
        {
            var statuses = await _deviceManagementUseCase.GetAllDeviceStatusAsync();
            
            DeviceStatuses.Clear();
            foreach (var status in statuses)
            {
                DeviceStatuses.Add(status);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "刷新設備狀態時發生異常");
            AddLogMessage($"刷新設備狀態異常: {ex.Message}");
        }
    }

    private void ClearLogs()
    {
        LogMessages.Clear();
        AddLogMessage("日誌已清除");
    }

    private void ShowSettings()
    {
        IsSettingsVisible = true;
        AddLogMessage("顯示設定面板");
    }

    private void HideSettings()
    {
        IsSettingsVisible = false;
        AddLogMessage("隱藏設定面板");
    }

    private async Task SaveDeviceSettingsAsync()
    {
        try
        {
            if (DeviceSettingsViewModel != null)
            {
                await DeviceSettingsViewModel.SaveSettingsAsync();
                AddLogMessage("設定保存完成");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "保存設定時發生異常");
            AddLogMessage($"保存設定異常: {ex.Message}");
        }
    }

    private void ShowManualControl()
    {
        try
        {
            _windowService.ShowManualControlWindow();
            AddLogMessage("開啟手動控制視窗");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "開啟手動控制視窗時發生異常");
            AddLogMessage($"開啟手動控制視窗異常: {ex.Message}");
        }
    }

    private void AddLogMessage(string message)
    {
        var timestamp = DateTime.Now.ToString("HH:mm:ss");
        LogMessages.Add($"[{timestamp}] {message}");

        if (LogMessages.Count > 1000)
        {
            LogMessages.RemoveAt(0);
        }
    }

    private void InitializeSampleWorkflow()
    {
        var workflow = new Workflow
        {
            Name = "示範工作流程",
            Description = "這是一個示範工作流程，展示基本的自動化操作"
        };

        workflow.AddStep(new WorkflowStep
        {
            Id = 1,
            Name = "初始化",
            ActionType = WorkflowActionType.Wait,
            Parameters = new System.Collections.Generic.Dictionary<string, object> { { "Duration", 1000 } },
            Description = "系統初始化等待"
        });

        workflow.AddStep(new WorkflowStep
        {
            Id = 2,
            Name = "移動到取料位置",
            ActionType = WorkflowActionType.ArmMove,
            Parameters = new System.Collections.Generic.Dictionary<string, object>
            {
                {
                    "Position", new Position
                    {
                        Name = "取料位置",
                        X = 100,
                        Y = 200,
                        Z = 50,
                        Type = PositionType.PickPosition
                    }
                }
            },
            Description = "機械手臂移動到取料位置"
        });

        workflow.AddStep(new WorkflowStep
        {
            Id = 3,
            Name = "執行取料",
            ActionType = WorkflowActionType.ArmPick,
            Parameters = new System.Collections.Generic.Dictionary<string, object>
            {
                {
                    "Position", new Position
                    {
                        Name = "取料位置",
                        X = 100,
                        Y = 200,
                        Z = 50,
                        Type = PositionType.PickPosition
                    }
                }
            },
            Description = "執行取料動作"
        });

        workflow.AddStep(new WorkflowStep
        {
            Id = 4,
            Name = "移動到放料位置",
            ActionType = WorkflowActionType.ArmMove,
            Parameters = new System.Collections.Generic.Dictionary<string, object>
            {
                {
                    "Position", new Position
                    {
                        Name = "放料位置",
                        X = 300,
                        Y = 400,
                        Z = 80,
                        Type = PositionType.PlacePosition
                    }
                }
            },
            Description = "機械手臂移動到放料位置"
        });

        workflow.AddStep(new WorkflowStep
        {
            Id = 5,
            Name = "執行放料",
            ActionType = WorkflowActionType.ArmPlace,
            Parameters = new System.Collections.Generic.Dictionary<string, object>
            {
                {
                    "Position", new Position
                    {
                        Name = "放料位置",
                        X = 300,
                        Y = 400,
                        Z = 80,
                        Type = PositionType.PlacePosition
                    }
                }
            },
            Description = "執行放料動作"
        });

        workflow.AddStep(new WorkflowStep
        {
            Id = 6,
            Name = "完成等待",
            ActionType = WorkflowActionType.Wait,
            Parameters = new System.Collections.Generic.Dictionary<string, object> { { "Duration", 500 } },
            Description = "工作流程完成等待"
        });

        CurrentWorkflow = workflow;
    }

    // 簡單的命令實現
    public ICommand ConnectDevicesCommand => new DelegateCommand(async () => await ConnectDevicesAsync());
    public ICommand DisconnectDevicesCommand => new DelegateCommand(async () => await DisconnectDevicesAsync());
    public ICommand StartWorkflowCommand => new DelegateCommand(async () => await StartWorkflowAsync());
    public ICommand RefreshDeviceStatusCommand => new DelegateCommand(async () => await RefreshDeviceStatusAsync());
    public ICommand ClearLogsCommand => new DelegateCommand(ClearLogs);
    public ICommand ShowSettingsCommand => new DelegateCommand(ShowSettings);
    public ICommand HideSettingsCommand => new DelegateCommand(HideSettings);
    public ICommand SaveDeviceSettingsCommand => new DelegateCommand(async () => await SaveDeviceSettingsAsync());
    public ICommand ShowManualControlCommand => new DelegateCommand(ShowManualControl);
}

// 簡單的命令實現
public class DelegateCommand : ICommand
{
    private readonly Action _execute;
    private readonly Func<bool>? _canExecute;

    public DelegateCommand(Action execute, Func<bool>? canExecute = null)
    {
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;

    public void Execute(object? parameter) => _execute();
}