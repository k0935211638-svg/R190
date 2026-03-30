using System;
using System.ComponentModel;

namespace IndustrialAutomation.Domain.Entities;

public class IoChannel : INotifyPropertyChanged
{
    private bool _doValue;
    private bool _diValue;
    private DateTime _lastUpdateTime = DateTime.Now;
    
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    
    // 數位輸出配置
    public string DoAddress { get; set; } = string.Empty;
    public bool DoValue 
    { 
        get => _doValue;
        set 
        {
            if (_doValue != value)
            {
                _doValue = value;
                LastUpdateTime = DateTime.Now;
                OnPropertyChanged(nameof(DoValue));
                OnPropertyChanged(nameof(LastUpdateTime));
            }
        }
    }
    
    // 數位輸入配置
    public string DiAddress { get; set; } = string.Empty;
    public bool DiValue 
    { 
        get => _diValue;
        set 
        {
            if (_diValue != value)
            {
                _diValue = value;
                LastUpdateTime = DateTime.Now;
                OnPropertyChanged(nameof(DiValue));
                OnPropertyChanged(nameof(LastUpdateTime));
            }
        }
    }
    
    // 狀態信息
    public DateTime LastUpdateTime 
    { 
        get => _lastUpdateTime;
        set 
        {
            if (_lastUpdateTime != value)
            {
                _lastUpdateTime = value;
                OnPropertyChanged(nameof(LastUpdateTime));
            }
        }
    }
    
    public bool IsEnabled { get; set; } = true;
    public string Category { get; set; } = "General";
    
    // 顯示配置
    public string Icon { get; set; } = "🔌";
    public string Color { get; set; } = "#FF2196F3";

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}