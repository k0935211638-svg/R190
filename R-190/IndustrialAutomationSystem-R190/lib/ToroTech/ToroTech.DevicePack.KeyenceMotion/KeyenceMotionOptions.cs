using System.Collections.Generic;

namespace ToroTech.DevicePack.KeyenceMotion;

/// <summary>
/// Keyence Motion 控制器配置選項
/// </summary>
public class KeyenceMotionOptions
{
    /// <summary>PLC IP 地址</summary>
    public string IpAddress { get; set; } = "192.168.10.104";

    /// <summary>PLC 連接埠</summary>
    public int Port { get; set; } = 8501;

    /// <summary>軸數量 (預設 4 軸)</summary>
    public int AxisCount { get; set; } = 4;

    /// <summary>使用 Protocol A (CR/LF) 或 Protocol B (STX/ETX)</summary>
    public bool UseProtocolA { get; set; } = true;

    /// <summary>是否使用 Fake 控制器 (測試用)</summary>
    public bool UseFake { get; set; } = false;

    /// <summary>輪詢間隔 (毫秒)</summary>
    public int PollingIntervalMs { get; set; } = 50;

    /// <summary>連接逾時 (毫秒)</summary>
    public int ConnectionTimeoutMs { get; set; } = 5000;

    /// <summary>指令逾時 (毫秒)</summary>
    public int CommandTimeoutMs { get; set; } = 3000;

    /// <summary>脈衝每毫米 (PPU - Pulse Per Unit)</summary>
    public double PulsePerMm { get; set; } = 100.0;

    /// <summary>MC 功能塊地址配置</summary>
    public McAddressConfig McAddresses { get; set; } = new();

    /// <summary>軸參數配置</summary>
    public List<AxisParameterConfig> AxisParameters { get; set; } = new();
}

/// <summary>
/// MC 功能塊地址配置
/// </summary>
public class McAddressConfig
{
    /// <summary>MC_Power 基址 (EM1000 系列)</summary>
    public int McPowerBase { get; set; } = 1000;

    /// <summary>MC_Power 軸間距</summary>
    public int McPowerAxisOffset { get; set; } = 10;

    /// <summary>MC_MoveRelative 基址 (EM1600 系列)</summary>
    public int McMoveRelativeBase { get; set; } = 1600;

    /// <summary>MC_MoveRelative 軸間距</summary>
    public int McMoveRelativeAxisOffset { get; set; } = 20;

    /// <summary>MC_MoveAbsolute 基址 (EM2000 系列)</summary>
    public int McMoveAbsoluteBase { get; set; } = 2000;

    /// <summary>MC_MoveAbsolute 軸間距</summary>
    public int McMoveAbsoluteAxisOffset { get; set; } = 20;

    /// <summary>MC_GetStatus 基址 (EM2800 系列)</summary>
    public int McGetStatusBase { get; set; } = 2800;

    /// <summary>MC_GetStatus 軸間距</summary>
    public int McGetStatusAxisOffset { get; set; } = 40;

    /// <summary>MC_Home 基址 (EM3600 系列)</summary>
    public int McHomeBase { get; set; } = 3600;

    /// <summary>MC_Home 軸間距</summary>
    public int McHomeAxisOffset { get; set; } = 20;

    /// <summary>IO 輸入基址 (EM5000)</summary>
    public int IoInputBase { get; set; } = 5000;

    /// <summary>IO 輸出基址 (EM5100)</summary>
    public int IoOutputBase { get; set; } = 5100;
}

/// <summary>
/// 單軸參數配置
/// </summary>
public class AxisParameterConfig
{
    /// <summary>軸號 (1-based)</summary>
    public int AxisNumber { get; set; }

    /// <summary>軸名稱</summary>
    public string AxisName { get; set; } = "";

    /// <summary>預設速度 (mm/min)</summary>
    public double DefaultSpeed { get; set; } = 1000;

    /// <summary>加速時間 (ms)</summary>
    public int AccelerationTime { get; set; } = 1000;

    /// <summary>減速時間 (ms)</summary>
    public int DecelerationTime { get; set; } = 1000;

    /// <summary>JOG 速度 (mm/min)</summary>
    public double JogSpeed { get; set; } = 500;

    /// <summary>Home 速度 (mm/min)</summary>
    public double HomeSpeed { get; set; } = 500;

    /// <summary>Home 模式</summary>
    public int HomeMode { get; set; } = 1;

    /// <summary>Home 起始速度 (pulse/sec)</summary>
    public int HomeStartSpeed { get; set; } = 500;

    /// <summary>Home 爬行速度 (pulse/sec)</summary>
    public int HomeCreepSpeed { get; set; } = 500;

    /// <summary>Home 運行速度 (pulse/sec)</summary>
    public int HomeOpSpeed { get; set; } = 500;

    /// <summary>Home 加減速時間 (ms)</summary>
    public int AccDecTime { get; set; } = 1000;

    /// <summary>軟體正限位 (mm)</summary>
    public double? SoftLimitPositive { get; set; }

    /// <summary>軟體負限位 (mm)</summary>
    public double? SoftLimitNegative { get; set; }

    /// <summary>是否啟用</summary>
    public bool Enabled { get; set; } = true;
}
