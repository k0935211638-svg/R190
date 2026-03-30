using System;
using System.ComponentModel;

namespace ToroTech.DevicePack.KeyenceMotion;

/// <summary>
/// MC_AXIS_STS 軸狀態結構 - 對應 Keyence PLC 軸控制模組
/// </summary>
public class AxisStatus : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private int _axisNumber;
    private string _axisName = "";

    // EM2804 狀態位元 (16個)
    private bool _xActEn;      // bit 0: 動作就緒
    private bool _xActErr;     // bit 1: 動作使能錯誤
    private bool _xUnitErr;    // bit 2: 單元錯誤中
    private bool _xAxisBusy;   // bit 3: 軸控制中
    private bool _xLmtSpd;     // bit 4: 速度限制中
    private bool _xLmtTrq;     // bit 5: 扭力限制中
    private bool _xLmtSwF;     // bit 6: 正方向限位SW
    private bool _xLmtSwR;     // bit 7: 負方向限位SW
    private bool _xOrg;        // bit 8: 原點感測器
    private bool _xStop;       // bit 9: 停止感測器
    private bool _xSvEnd;      // bit 10: 伺服結束
    private bool _xSvRdy;      // bit 11: 伺服就緒
    private bool _xDrvAlm;     // bit 12: 驅動警報
    private bool _xSvOn;       // bit 13: 伺服 ON
    private bool _xZp;         // bit 14: 定位Z相
    private bool _xDclr;       // bit 15: 偏差計數器清除

    // 錯誤和警報代碼
    private ushort _unitErrID;
    private ushort _unitErrDetail1;
    private ushort _unitErrDetail2;
    private ushort _axErrID;
    private ushort _axWarnID;
    private ushort _drvAlmID;
    private ushort _ctrlSts;

    // 座標和速度
    private int _instCrd;    // 指令座標
    private int _instVel;    // 指令速度
    private int _curCrd;     // 當前座標
    private int _curVel;     // 當前速度

    private DateTime _lastUpdate;

    public int AxisNumber
    {
        get => _axisNumber;
        set { _axisNumber = value; OnPropertyChanged(nameof(AxisNumber)); }
    }

    public string AxisName
    {
        get => _axisName;
        set { _axisName = value; OnPropertyChanged(nameof(AxisName)); }
    }

    // 狀態位元屬性
    public bool XActEn { get => _xActEn; set { _xActEn = value; OnPropertyChanged(nameof(XActEn)); } }
    public bool XActErr { get => _xActErr; set { _xActErr = value; OnPropertyChanged(nameof(XActErr)); } }
    public bool XUnitErr { get => _xUnitErr; set { _xUnitErr = value; OnPropertyChanged(nameof(XUnitErr)); } }
    public bool XAxisBusy { get => _xAxisBusy; set { _xAxisBusy = value; OnPropertyChanged(nameof(XAxisBusy)); } }
    public bool XLmtSpd { get => _xLmtSpd; set { _xLmtSpd = value; OnPropertyChanged(nameof(XLmtSpd)); } }
    public bool XLmtTrq { get => _xLmtTrq; set { _xLmtTrq = value; OnPropertyChanged(nameof(XLmtTrq)); } }
    public bool XLmtSwF { get => _xLmtSwF; set { _xLmtSwF = value; OnPropertyChanged(nameof(XLmtSwF)); } }
    public bool XLmtSwR { get => _xLmtSwR; set { _xLmtSwR = value; OnPropertyChanged(nameof(XLmtSwR)); } }
    public bool XOrg { get => _xOrg; set { _xOrg = value; OnPropertyChanged(nameof(XOrg)); } }
    public bool XStop { get => _xStop; set { _xStop = value; OnPropertyChanged(nameof(XStop)); } }
    public bool XSvEnd { get => _xSvEnd; set { _xSvEnd = value; OnPropertyChanged(nameof(XSvEnd)); } }
    public bool XSvRdy { get => _xSvRdy; set { _xSvRdy = value; OnPropertyChanged(nameof(XSvRdy)); } }
    public bool XDrvAlm { get => _xDrvAlm; set { _xDrvAlm = value; OnPropertyChanged(nameof(XDrvAlm)); } }
    public bool XSvOn { get => _xSvOn; set { _xSvOn = value; OnPropertyChanged(nameof(XSvOn)); } }
    public bool XZp { get => _xZp; set { _xZp = value; OnPropertyChanged(nameof(XZp)); } }
    public bool XDclr { get => _xDclr; set { _xDclr = value; OnPropertyChanged(nameof(XDclr)); } }

    // 錯誤代碼屬性
    public ushort UnitErrID { get => _unitErrID; set { _unitErrID = value; OnPropertyChanged(nameof(UnitErrID)); OnPropertyChanged(nameof(UnitErrText)); } }
    public ushort UnitErrDetail1 { get => _unitErrDetail1; set { _unitErrDetail1 = value; OnPropertyChanged(nameof(UnitErrDetail1)); } }
    public ushort UnitErrDetail2 { get => _unitErrDetail2; set { _unitErrDetail2 = value; OnPropertyChanged(nameof(UnitErrDetail2)); } }
    public ushort AxErrID { get => _axErrID; set { _axErrID = value; OnPropertyChanged(nameof(AxErrID)); OnPropertyChanged(nameof(AxErrText)); } }
    public ushort AxWarnID { get => _axWarnID; set { _axWarnID = value; OnPropertyChanged(nameof(AxWarnID)); OnPropertyChanged(nameof(AxWarnText)); } }
    public ushort DrvAlmID { get => _drvAlmID; set { _drvAlmID = value; OnPropertyChanged(nameof(DrvAlmID)); OnPropertyChanged(nameof(DrvAlmText)); } }
    public ushort CtrlSts { get => _ctrlSts; set { _ctrlSts = value; OnPropertyChanged(nameof(CtrlSts)); } }

    // 座標和速度屬性
    public int InstCrd { get => _instCrd; set { _instCrd = value; OnPropertyChanged(nameof(InstCrd)); OnPropertyChanged(nameof(InstCrdMm)); } }
    public int InstVel { get => _instVel; set { _instVel = value; OnPropertyChanged(nameof(InstVel)); OnPropertyChanged(nameof(InstVelMmMin)); } }
    public int CurCrd { get => _curCrd; set { _curCrd = value; OnPropertyChanged(nameof(CurCrd)); OnPropertyChanged(nameof(CurCrdMm)); } }
    public int CurVel { get => _curVel; set { _curVel = value; OnPropertyChanged(nameof(CurVel)); OnPropertyChanged(nameof(CurVelMmMin)); } }

    public DateTime LastUpdate { get => _lastUpdate; set { _lastUpdate = value; OnPropertyChanged(nameof(LastUpdate)); } }

    // 計算屬性（轉換為 mm 和 mm/min）- 預設 100 pulse = 1mm
    public double PulsePerMm { get; set; } = 100.0;
    public double InstCrdMm => _instCrd / PulsePerMm;
    public double CurCrdMm => _curCrd / PulsePerMm;
    public double InstVelMmMin => (_instVel * 60.0) / PulsePerMm;
    public double CurVelMmMin => (_curVel * 60.0) / PulsePerMm;

    // 錯誤代碼文字描述
    public string UnitErrText => _unitErrID == 0 ? "正常" : $"錯誤 0x{_unitErrID:X4}";
    public string AxErrText => _axErrID == 0 ? "正常" : GetAxisErrorDescription(_axErrID);
    public string AxWarnText => _axWarnID == 0 ? "正常" : $"警告 0x{_axWarnID:X4}";
    public string DrvAlmText => _drvAlmID == 0 ? "正常" : $"驅動器警報 0x{_drvAlmID:X4}";

    // 整體狀態
    public bool HasError => _xActErr || _xUnitErr || _axErrID != 0 || _drvAlmID != 0;
    public bool HasWarning => _axWarnID != 0;
    public string OverallStatus
    {
        get
        {
            if (HasError) return "錯誤";
            if (HasWarning) return "警告";
            if (_xSvOn) return "運行中";
            return "就緒";
        }
    }

    // 向後相容屬性
    public bool SvOn => _xSvOn;
    public bool ActEn => _xActEn;
    public bool ActErr => _xActErr;
    public bool UnitErr => _xUnitErr;
    public bool AxisBusy => _xAxisBusy;
    public int CurrentPosition => _curCrd;
    public int CurrentVelocity => _curVel;
    public bool NegLimit => _xLmtSwR;
    public bool PosLimit => _xLmtSwF;
    public bool HomeLimit => _xOrg;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    /// <summary>
    /// 從16位元狀態字解析狀態位元
    /// </summary>
    public void ParseStatusWord(ushort statusWord)
    {
        XActEn = (statusWord & 0x0001) != 0;
        XActErr = (statusWord & 0x0002) != 0;
        XUnitErr = (statusWord & 0x0004) != 0;
        XAxisBusy = (statusWord & 0x0008) != 0;
        XLmtSpd = (statusWord & 0x0010) != 0;
        XLmtTrq = (statusWord & 0x0020) != 0;
        XLmtSwF = (statusWord & 0x0040) != 0;
        XLmtSwR = (statusWord & 0x0080) != 0;
        XOrg = (statusWord & 0x0100) != 0;
        XStop = (statusWord & 0x0200) != 0;
        XSvEnd = (statusWord & 0x0400) != 0;
        XSvRdy = (statusWord & 0x0800) != 0;
        XDrvAlm = (statusWord & 0x1000) != 0;
        XSvOn = (statusWord & 0x2000) != 0;
        XZp = (statusWord & 0x4000) != 0;
        XDclr = (statusWord & 0x8000) != 0;
        LastUpdate = DateTime.Now;
    }

    private static string GetAxisErrorDescription(ushort errCode)
    {
        return errCode switch
        {
            0x0000 => "正常",
            0x0001 => "超速錯誤",
            0x0002 => "定位超時",
            0x0003 => "正向限位",
            0x0004 => "負向限位",
            0x0005 => "編碼器錯誤",
            0x0006 => "超載錯誤",
            0x0007 => "驅動器未就緒",
            0x0008 => "緊急停止",
            0x0009 => "參數錯誤",
            0x000A => "通訊錯誤",
            _ => $"錯誤 0x{errCode:X4}"
        };
    }
}

/// <summary>
/// 軸參數配置 - 單個軸的運行時設定
/// </summary>
public class AxisParameter : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    private int _axisNumber;
    private string _axisName = "";
    private double _speed = 1000;
    private int _accelerationTime = 1000;
    private int _decelerationTime = 1000;
    private double _jogSpeed = 500;
    private double _homeSpeed = 500;
    private bool _enabled = true;
    private string _notes = "";

    public int AxisNumber
    {
        get => _axisNumber;
        set { _axisNumber = value; OnPropertyChanged(nameof(AxisNumber)); }
    }

    public string AxisName
    {
        get => _axisName;
        set { _axisName = value; OnPropertyChanged(nameof(AxisName)); }
    }

    public double Speed
    {
        get => _speed;
        set { _speed = value; OnPropertyChanged(nameof(Speed)); }
    }

    public int AccelerationTime
    {
        get => _accelerationTime;
        set { _accelerationTime = value; OnPropertyChanged(nameof(AccelerationTime)); }
    }

    public int DecelerationTime
    {
        get => _decelerationTime;
        set { _decelerationTime = value; OnPropertyChanged(nameof(DecelerationTime)); }
    }

    public double JogSpeed
    {
        get => _jogSpeed;
        set { _jogSpeed = value; OnPropertyChanged(nameof(JogSpeed)); }
    }

    public double HomeSpeed
    {
        get => _homeSpeed;
        set { _homeSpeed = value; OnPropertyChanged(nameof(HomeSpeed)); }
    }

    public bool Enabled
    {
        get => _enabled;
        set { _enabled = value; OnPropertyChanged(nameof(Enabled)); }
    }

    public string Notes
    {
        get => _notes;
        set { _notes = value; OnPropertyChanged(nameof(Notes)); }
    }

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

/// <summary>
/// 警報歷史記錄
/// </summary>
public class AlarmHistoryItem
{
    public DateTime Timestamp { get; set; }
    public int AxisNumber { get; set; }
    public string AxisName { get; set; } = "";
    public string AlarmType { get; set; } = "";
    public ushort AlarmCode { get; set; }
    public string Description { get; set; } = "";
    public string Severity { get; set; } = "";
}
