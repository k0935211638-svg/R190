using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public partial class IoControlViewModel : ObservableObject
{
    private readonly ILogger<IoControlViewModel> _logger;
    private readonly IPlcController _plcController;
    
    [ObservableProperty]
    private bool _isConnected;
    
    [ObservableProperty]
    private string _connectionStatus = "未連接";
    
    [ObservableProperty]
    private ObservableCollection<IoChannelViewModel> _ioChannels = new();

    public IoControlViewModel(ILogger<IoControlViewModel> logger, IPlcController plcController)
    {
        _logger = logger;
        _plcController = plcController;
        
        InitializeIoChannels();
        
        // 訂閱PLC連接狀態變化
        IsConnected = _plcController.IsConnected;
        UpdateConnectionStatus();
    }

    private void InitializeIoChannels()
    {
        // 預設IO通道配置
        var defaultChannels = new[]
        {
            new IoChannel 
            { 
                Name = "氣缸1控制", 
                Description = "主工作氣缸的進退控制", 
                DoAddress = "0", 
                DiAddress = "0",
                Icon = "🔧",
                Category = "執行器"
            },
            new IoChannel 
            { 
                Name = "夾爪控制", 
                Description = "機械手臂夾爪開關控制", 
                DoAddress = "1", 
                DiAddress = "1",
                Icon = "🤏",
                Category = "執行器"
            },
            new IoChannel 
            { 
                Name = "警示燈", 
                Description = "系統狀態警示燈控制", 
                DoAddress = "2", 
                DiAddress = "2",
                Icon = "💡",
                Category = "指示燈"
            },
            new IoChannel 
            { 
                Name = "傳送帶", 
                Description = "產品傳送帶啟停控制", 
                DoAddress = "3", 
                DiAddress = "3",
                Icon = "⚙️",
                Category = "傳動系統"
            },
            new IoChannel 
            { 
                Name = "感應器1", 
                Description = "工件到位感應器", 
                DoAddress = "4", 
                DiAddress = "4",
                Icon = "📡",
                Category = "感應器"
            },
            new IoChannel 
            { 
                Name = "電磁閥1", 
                Description = "氣路控制電磁閥", 
                DoAddress = "5", 
                DiAddress = "5",
                Icon = "🌊",
                Category = "氣動元件"
            }
        };

        IoChannels.Clear();
        foreach (var channel in defaultChannels)
        {
            var channelViewModel = new IoChannelViewModel(channel, this);
            IoChannels.Add(channelViewModel);
        }
    }

    [RelayCommand]
    private async Task ConnectAsync()
    {
        try
        {
            _logger.LogInformation("嘗試連接PLC進行IO控制");
            
            var result = await _plcController.ConnectAsync();
            if (result.IsSuccess)
            {
                IsConnected = true;
                ConnectionStatus = "已連接";
                _logger.LogInformation("PLC連接成功");
                
                // 開始定期刷新DI狀態
                await StartDiPollingAsync();
            }
            else
            {
                IsConnected = false;
                ConnectionStatus = "連接失敗";
                _logger.LogError("PLC連接失敗: {Message}", result.Message);
            }
        }
        catch (Exception ex)
        {
            IsConnected = false;
            ConnectionStatus = "連接異常";
            _logger.LogError(ex, "PLC連接時發生異常");
        }
        
        UpdateConnectionStatus();
    }

    [RelayCommand]
    private async Task DisconnectAsync()
    {
        try
        {
            _logger.LogInformation("斷開PLC連接");
            
            var result = await _plcController.DisconnectAsync();
            IsConnected = false;
            ConnectionStatus = "已斷開";
            
            _logger.LogInformation("PLC已斷開連接");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PLC斷開連接時發生異常");
        }
        
        UpdateConnectionStatus();
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (!IsConnected) return;
        
        try
        {
            _logger.LogDebug("刷新IO狀態");
            
            foreach (var channel in IoChannels)
            {
                await RefreshChannelAsync(channel);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "刷新IO狀態時發生異常");
        }
    }

    [RelayCommand]
    private async Task ToggleDo(IoChannelViewModel channel)
    {
        if (!IsConnected || channel == null) return;

        try
        {
            _logger.LogInformation("切換DO狀態: {Channel} -> {NewValue}", 
                channel.Channel.Name, !channel.Channel.DoValue);
            
            var newValue = !channel.Channel.DoValue;
            var address = int.Parse(channel.Channel.DoAddress);
            
            var result = await _plcController.WriteDOAsync(address, newValue);
            if (result.IsSuccess)
            {
                // 直接設定Channel的DoValue，會自動觸發PropertyChanged事件
                channel.Channel.DoValue = newValue;
                
                _logger.LogInformation("DO狀態更新成功: {Channel} = {Value}", 
                    channel.Channel.Name, newValue);
            }
            else
            {
                _logger.LogError("DO狀態更新失敗: {Message}", result.Message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "切換DO狀態時發生異常: {Channel}", channel.Channel.Name);
        }
    }

    private async Task RefreshChannelAsync(IoChannelViewModel channel)
    {
        try
        {
            // 讀取DI狀態 - DI需要從PLC讀取即時狀態
            var diAddress = int.Parse(channel.Channel.DiAddress);
            var diResult = await _plcController.ReadDIAsync(diAddress);
            
            if (diResult.IsSuccess)
            {
                var oldDiValue = channel.Channel.DiValue;
                // 直接設定Channel的DiValue，會自動觸發PropertyChanged事件
                channel.Channel.DiValue = diResult.Data;
                
                if (oldDiValue != diResult.Data)
                {
                    _logger.LogDebug("DI狀態變化: {Channel} {OldValue} -> {NewValue}", 
                        channel.Channel.Name, oldDiValue, diResult.Data);
                }
            }
            
            // DO狀態由本地維護，當用戶點擊或PLC寫入成功時會自動更新
            // 不需要額外從PLC讀取DO狀態，因為我們控制DO的輸出
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "讀取DI狀態失敗: {Channel}", channel.Channel.Name);
        }
    }

    private async Task StartDiPollingAsync()
    {
        _logger.LogInformation("開始即時IO狀態監控");
        
        _ = Task.Run(async () =>
        {
            while (IsConnected)
            {
                try
                {
                    await RefreshAsync();
                    await Task.Delay(200); // 每200ms刷新一次，提供更即時的響應
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "IO狀態監控時發生異常");
                    await Task.Delay(2000); // 錯誤時等待2秒後重試
                }
            }
            
            _logger.LogInformation("即時IO狀態監控已停止");
        });
    }

    private void UpdateConnectionStatus()
    {
        ConnectionStatus = IsConnected ? "已連接" : "未連接";
    }
}

public partial class IoChannelViewModel : ObservableObject, IDisposable
{
    private bool _disposed = false;
    
    public IoChannel Channel { get; }
    public IoControlViewModel Parent { get; }

    public IoChannelViewModel(IoChannel channel, IoControlViewModel parent)
    {
        Channel = channel;
        Parent = parent;
        
        // 訂閱Channel的屬性變化以實現即時更新
        Channel.PropertyChanged += OnChannelPropertyChanged;
    }

    private void OnChannelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // 當底層IoChannel的屬性變化時，通知UI更新
        switch (e.PropertyName)
        {
            case nameof(IoChannel.DoValue):
                OnPropertyChanged(nameof(DoValue));
                break;
            case nameof(IoChannel.DiValue):
                OnPropertyChanged(nameof(DiValue));
                break;
            case nameof(IoChannel.LastUpdateTime):
                OnPropertyChanged(nameof(LastUpdateTime));
                break;
        }
    }

    public string Name => Channel.Name;
    public string Description => Channel.Description;
    public string DoAddress => Channel.DoAddress;
    public string DiAddress => Channel.DiAddress;
    
    public bool DoValue 
    { 
        get => Channel.DoValue;
        set
        {
            if (Channel.DoValue != value && Parent.IsConnected)
            {
                _ = Parent.ToggleDoCommand.ExecuteAsync(this);
            }
        }
    }
    
    public bool DiValue => Channel.DiValue;
    public DateTime LastUpdateTime => Channel.LastUpdateTime;
    public string Icon => Channel.Icon;

    public new void OnPropertyChanged(string? propertyName)
    {
        base.OnPropertyChanged(propertyName);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            Channel.PropertyChanged -= OnChannelPropertyChanged;
            _disposed = true;
        }
    }
}