using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using IndustrialAutomation.Infrastructure.Controllers;
using IndustrialAutomation.Application.Services;
using IndustrialAutomation.Application.Interfaces;

namespace IndustrialAutomation.InterfaceAdapters.ViewModels;

public partial class IoControlPageViewModel : ObservableObject, IPlcIoService
{
    private readonly ILogger<IoControlPageViewModel> _logger;
    private readonly SimplePlcController _plcController;
    private readonly RobotConnectionService? _robotConnectionService;
    private readonly IEpsonRobotController? _robotController; // 用於直接 SPEL API 控制

    // 記錄每個按鈕的狀態 (地址,位元) -> 是否為ON
    private readonly Dictionary<(string address, int bitValue), bool> _buttonStates = new();

    // 記錄當前的累積值
    private int _currentEm5100Value = 0;
    private int _currentEm5101Value = 0;
    private int _currentEm5102Value = 0;
    private int _currentEm5103Value = 0;
    private int _currentEm5104Value = 0;
    private int _currentEm5105Value = 0;
    private int _currentEm5106Value = 0;
    private int _currentEm5107Value = 0;

    // IN 狀態讀取計時器
    private DispatcherTimer? _inputReadTimer;

    [ObservableProperty]
    private bool _isConnected;

    [ObservableProperty]
    private string _statusText = "未連接";

    [ObservableProperty]
    private string _statusColor = "Black";

    [ObservableProperty]
    private string _em5100ValueText = "---";

    [ObservableProperty]
    private string _em5101ValueText = "---";

    [ObservableProperty]
    private string _em5000ValueText = "---";

    [ObservableProperty]
    private string _feederAxisPositionText = "---";

    [ObservableProperty]
    private string _feederAxisStatusColor = "#FFF3CD";

    [ObservableProperty]
    private ObservableCollection<string> _logMessages = new();

    // IN 狀態指示器集合 (96個IN: 6 EM words × 16 bits)
    [ObservableProperty]
    private ObservableCollection<InputIndicatorViewModel> _inputIndicators = new();

    // OUT 按鈕集合 (64個OUT: 4 EM words × 16 bits)
    [ObservableProperty]
    private ObservableCollection<OutputButtonViewModel> _outputButtons = new();

    // Robot IO 集合
    [ObservableProperty]
    private ObservableCollection<InputIndicatorViewModel> _robotInputIndicators = new();

    [ObservableProperty]
    private ObservableCollection<OutputButtonViewModel> _robotOutputButtons = new();

    public IoControlPageViewModel(
        ILogger<IoControlPageViewModel> logger,
        SimplePlcController plcController,
        RobotConnectionService? robotConnectionService = null,
        IEpsonRobotController? robotController = null)
    {
        _logger = logger;
        _plcController = plcController;
        _robotConnectionService = robotConnectionService;
        _robotController = robotController;

        InitializeInputIndicators();
        InitializeOutputButtons();
        InitializeRobotInputIndicators();
        InitializeRobotOutputButtons();
        InitializeInputReadTimer();

        AppendLog("PLC IO控制系統已啟動 (M1251 氣嘴組裝)");

        // 自動連接PLC
        _ = Task.Run(async () =>
        {
            await Task.Delay(1000); // 等待UI完全載入
            await ConnectAsync();
        });
    }

    private void InitializeInputIndicators()
    {
        // 24BJ8 M1251 氣嘴組裝 - 128 個 IN (EM5000-EM5007, 8 words × 16 bits)
        var inputNames = new string[]
        {
            // EM5000 (bits 0-15) = IN1-IN16 主軌道區
            "急停檢知",                         // IN1
            "啟動按鈕(預留)",                   // IN2
            "正壓檢知",                         // IN3
            "門檢信號(主機)",                   // IN4
            "(空)",                             // IN5
            "Buffer區滿料檢知",                 // IN6
            "Buffer區進料到位檢知",             // IN7
            "Buffer阻擋氣缸上位檢知",           // IN8
            "Buffer阻擋氣缸下位檢知",           // IN9
            "軌道載板進料到位檢知",             // IN10
            "頂升氣缸上位檢知",                 // IN11
            "頂升氣缸下位檢知",                 // IN12
            "出料阻擋氣缸上位檢知",             // IN13
            "出料阻擋氣缸下位檢知",             // IN14
            "軌道載板拔出料檢知",               // IN15
            "底蓋有料檢知",                     // IN16

            // EM5001 (bits 0-15) = IN17-IN32 安全模組+氣嘴上料機
            "(空)",                             // IN17
            "(空)",                             // IN18
            "接收到安全模組反饋2",               // IN19
            "接收到安全模組反饋3",               // IN20
            "接收到安全模組反饋4",               // IN21
            "(空)",                             // IN22
            "氣嘴上料機有料檢知",               // IN23
            "氣嘴上料機輸送帶有料檢知",         // IN24
            "氣嘴上料機缺料檢知",               // IN25
            "氣嘴上料機到位檢知",               // IN26
            "氣嘴上料機上頂氣缸上位",           // IN27
            "氣嘴上料機上頂氣缸下位",           // IN28
            "氣嘴上料機阻擋氣缸前位",           // IN29
            "氣嘴上料機阻擋氣缸後位",           // IN30
            "氣嘴上料機輸送帶運作警報",         // IN31
            "(空)",                             // IN32

            // EM5002 (bits 0-15) = IN33-IN48 螺絲機+旋轉馬達
            "螺絲機吸嘴真空檢知",               // IN33
            "接收到螺絲機A1 Alarm訊號",         // IN34
            "收到螺絲機A1 Fastening OK訊號",    // IN35
            "接收到螺絲上料Ready訊號",           // IN36
            "螺絲上料機到料檢知",               // IN37
            "螺絲機閥門下壓到位檢知加1",        // IN38
            "螺絲機閥門下壓到位檢知加2",        // IN39
            "螺絲機Y軸氣缸前位檢知",            // IN40
            "螺絲機Y軸氣缸後位檢知",            // IN41
            "螺絲機Z軸氣缸上位",                // IN42
            "螺絲機Z軸氣缸下位",                // IN43
            "(空)",                             // IN44
            "旋轉馬達工位一(原點)",             // IN45
            "旋轉馬達工位二",                   // IN46
            "旋轉馬達工位三",                   // IN47
            "(空)",                             // IN48

            // EM5003 (bits 0-15) = IN49-IN64 下層軌道+拉載+升降
            "下層軌道進板進料到位檢知",         // IN49
            "下層出料阻擋氣缸上位檢知",         // IN50
            "下層出料阻擋氣缸下位檢知",         // IN51
            "下層軌道載板進料滿料檢知",         // IN52
            "拉載Y軸氣缸前位檢知",              // IN53
            "拉載Y軸氣缸後位",                  // IN54
            "拉載Z軸氣缸上位",                  // IN55
            "拉載Z軸氣缸下位",                  // IN56
            "下層升降氣缸上位檢知",             // IN57
            "下層升降氣缸下位檢知",             // IN58
            "下層升降氣缸下位有料檢知",         // IN59
            "下層升降氣缸上位有料檢知",         // IN60
            "氣嘴上料機推大氣缸前位",           // IN61 (新增)
            "氣嘴上料機側推大氣缸前位",         // IN62 (新增)
            "(空)",                             // IN63
            "(空)",                             // IN64

            // EM5004 (bits 0-15) = IN65-IN80 旋轉馬達工位+取料區
            "旋轉馬達工位一-解鎖氣缸前位",     // IN65
            "旋轉馬達工位一-解鎖氣缸後位",     // IN66
            "旋轉馬達工位二-套位氣缸前位",     // IN67
            "旋轉馬達工位二-套位氣缸後位",     // IN68
            "旋轉馬達工位三-解鎖氣缸前位",     // IN69
            "旋轉馬達工位三-解鎖氣缸後位",     // IN70
            "旋轉區側頂氣缸前位",               // IN71
            "旋轉區側頂氣缸後位",               // IN72
            "旋轉區旋轉氣缸前位",               // IN73
            "旋轉區旋轉氣缸到位",               // IN74
            "旋轉區上頂氣缸上位",               // IN75
            "旋轉區上頂氣缸下位",               // IN76
            "取料Y軸氣缸前位",                  // IN77
            "取料Y軸氣缸後位",                  // IN78
            "取料Z軸氣缸上位",                  // IN79
            "取料Z軸氣缸下位",                  // IN80

            // EM5005 (bits 0-15) = IN81-IN96 取料+旋轉區檢知
            "取料真空檢知",                     // IN81
            "旋轉區原位有料檢知",               // IN82
            "旋轉區到位有料檢知",               // IN83
            "(空)",                             // IN84
            "(空)",                             // IN85
            "(空)",                             // IN86
            "(空)",                             // IN87
            "(空)",                             // IN88
            "(空)",                             // IN89
            "(空)",                             // IN90
            "(空)",                             // IN91
            "(空)",                             // IN92
            "(空)",                             // IN93
            "(空)",                             // IN94
            "(空)",                             // IN95
            "(空)",                             // IN96

            // EM5006 (bits 0-15) = IN97-IN112 夾爪+出料移載
            "夾爪移載氣缸取料位檢知",           // IN97
            "夾爪移載氣缸出料位檢知",           // IN98
            "夾抓升降1(包)氣缸上位檢知",        // IN99
            "夾抓升降1(包)氣缸下位檢知",        // IN100
            "夾抓升降2(包)氣缸上位檢知",        // IN101
            "夾抓升降2(包)氣缸下位檢知",        // IN102
            "夾抓旋轉氣缸取料到位檢知",         // IN103
            "夾抓旋轉氣缸出料位檢知",           // IN104
            "夾抓氣缸夾位檢知",                 // IN105
            "夾抓氣缸開位檢知",                 // IN106
            "夾抓真空檢知",                     // IN107
            "夾抓上料檢知",                     // IN108
            "出料移載氣缸進位檢知",             // IN109
            "出料移載氣缸出料位檢知",           // IN110
            "出料升降氣缸上位檢知",             // IN111
            "出料升降氣缸下位檢知",             // IN112

            // EM5007 (bits 0-15) = IN113-IN128 出料夾抓+包裝機
            "出料夾抓氣缸夾位檢知",             // IN113
            "出料夾抓氣缸開位檢知",             // IN114
            "出料夾抓有料擋板檢知",             // IN115
            "(空)",                             // IN116
            "(空)",                             // IN117
            "(空)",                             // IN118
            "接收包裝機要料信號",               // IN119
            "接收包裝機Ready信號",              // IN120
            "(空)",                             // IN121
            "(空)",                             // IN122
            "(空)",                             // IN123
            "(空)",                             // IN124
            "(空)",                             // IN125
            "(空)",                             // IN126
            "(空)",                             // IN127
            "(空)",                             // IN128
        };

        for (int i = 0; i < 128; i++)
        {
            InputIndicators.Add(new InputIndicatorViewModel
            {
                InNumber = i + 1,
                Name = inputNames[i],
                IsOn = false
            });
        }
    }

    private void InitializeOutputButtons()
    {
        // 24BJ8 M1251 氣嘴組裝 - 128 個 OUT (EM5100-EM5107, 8 words × 16 bits)
        var outputNames = new string[]
        {
            // EM5100 (bits 0-15) = OUT1-OUT16 警示燈+主軌道區
            "蜂鳴器(主機)",                     // OUT1
            "紅燈(主機)",                       // OUT2
            "綠燈(主機)",                       // OUT3
            "黃燈(主機)",                       // OUT4
            "上視覺光源",                       // OUT5
            "(空)",                             // OUT6
            "Buffer阻擋氣缸電磁閥開",           // OUT7
            "Buffer阻擋氣缸電磁閥下",           // OUT8
            "頂升氣缸電磁閥上",                 // OUT9
            "頂升氣缸電磁閥下",                 // OUT10
            "出料阻擋氣缸電磁閥上",             // OUT11
            "出料阻擋氣缸電磁閥下",             // OUT12
            "(空)",                             // OUT13
            "(空)",                             // OUT14
            "(空)",                             // OUT15
            "(空)",                             // OUT16

            // EM5101 (bits 0-15) = OUT17-OUT32 安全模組+氣嘴上料機
            "安全模組復位",                     // OUT17
            "緩慢釋放電磁閥",                   // OUT18
            "(空)",                             // OUT19
            "(空)",                             // OUT20
            "(空)",                             // OUT21
            "(空)",                             // OUT22
            "氣嘴上料機阻擋氣缸電磁閥前",       // OUT23
            "氣嘴上料機阻擋氣缸電磁閥後",       // OUT24
            "氣嘴上料機上頂氣缸電磁閥上",       // OUT25
            "氣嘴上料機上頂氣缸電磁閥下",       // OUT26
            "氣嘴上料機輸送帶啟動",             // OUT27
            "氣嘴上料機振動盤啟動",             // OUT28
            "氣嘴上料機真空吸",                 // OUT29
            "(空)",                             // OUT30
            "(空)",                             // OUT31
            "(空)",                             // OUT32

            // EM5102 (bits 0-15) = OUT33-OUT48 螺絲機
            "螺絲機吸嘴真空吸",                 // OUT33
            "螺絲機吸嘴真空破",                 // OUT34
            "螺絲機A1 INTPUT 1 select1",        // OUT35
            "螺絲機A1 INTPUT 2 select2",        // OUT36
            "螺絲機A1 INTPUT 4 Start",          // OUT37
            "螺絲機A1 INTPUT 8 Reset",          // OUT38
            "螺絲機Y軸氣缸電磁閥開",            // OUT39
            "螺絲機Y軸氣缸電磁閥閉",            // OUT40
            "螺絲機Z軸氣缸電磁閥上",            // OUT41
            "螺絲機Z軸氣缸電磁閥下",            // OUT42
            "(空)",                             // OUT43
            "(空)",                             // OUT44
            "(空)",                             // OUT45
            "(空)",                             // OUT46
            "(空)",                             // OUT47
            "(空)",                             // OUT48

            // EM5103 (bits 0-15) = OUT49-OUT64 下層軌道+拉載+升降
            "下層出料阻擋氣缸電磁閥上",         // OUT49
            "下層出料阻擋氣缸電磁閥下",         // OUT50
            "拉載Y軸氣缸電磁閥開",              // OUT51
            "拉載Y軸氣缸電磁閥閉",              // OUT52
            "拉載Z軸氣缸電磁閥上",              // OUT53
            "拉載Z軸氣缸電磁閥下",              // OUT54
            "下層升降氣缸電磁閥上",             // OUT55
            "下層升降氣缸電磁閥下",             // OUT56
            "氣嘴上料機推大氣缸電磁閥開",       // OUT57 (新增)
            "氣嘴上料機側推大氣缸電磁閥開",     // OUT58 (新增)
            "(空)",                             // OUT59
            "(空)",                             // OUT60
            "(空)",                             // OUT61
            "(空)",                             // OUT62
            "(空)",                             // OUT63
            "(空)",                             // OUT64

            // EM5104 (bits 0-15) = OUT65-OUT80 旋轉馬達工位+取料區
            "旋轉馬達工位一-解鎖氣缸電磁閥開",  // OUT65
            "旋轉馬達工位一-解鎖氣缸電磁閥閉",  // OUT66
            "旋轉馬達工位二-套位氣缸電磁閥開",  // OUT67
            "旋轉馬達工位二-套位氣缸電磁閥閉",  // OUT68
            "旋轉馬達工位三-解鎖氣缸電磁閥開",  // OUT69
            "旋轉馬達工位三-解鎖氣缸電磁閥閉",  // OUT70
            "旋轉區側頂氣缸電磁閥開",           // OUT71
            "旋轉區側頂氣缸電磁閥閉",           // OUT72
            "旋轉區旋轉氣缸電磁閥開",           // OUT73
            "旋轉區旋轉氣缸電磁閥關閉",         // OUT74
            "旋轉區上頂氣缸電磁閥上",           // OUT75
            "旋轉區上頂氣缸電磁閥下",           // OUT76
            "取料Y軸氣缸電磁閥開",              // OUT77
            "取料Y軸氣缸電磁閥閉",              // OUT78
            "取料Z軸氣缸電磁閥上",              // OUT79
            "取料Z軸氣缸電磁閥下",              // OUT80

            // EM5105 (bits 0-15) = OUT81-OUT96 取料真空
            "取料真空吸",                       // OUT81
            "取料真空破",                       // OUT82
            "(空)",                             // OUT83
            "(空)",                             // OUT84
            "(空)",                             // OUT85
            "(空)",                             // OUT86
            "(空)",                             // OUT87
            "(空)",                             // OUT88
            "(空)",                             // OUT89
            "(空)",                             // OUT90
            "(空)",                             // OUT91
            "(空)",                             // OUT92
            "(空)",                             // OUT93
            "(空)",                             // OUT94
            "(空)",                             // OUT95
            "(空)",                             // OUT96

            // EM5106 (bits 0-15) = OUT97-OUT112 夾爪+出料移載
            "夾爪移載氣缸電磁閥取料",           // OUT97
            "夾爪移載氣缸電磁閥出料",           // OUT98
            "夾抓升降1(包)氣缸電磁閥上",        // OUT99
            "夾抓升降1(包)氣缸電磁閥下",        // OUT100
            "夾抓升降2(包)氣缸電磁閥上",        // OUT101
            "夾抓升降2(包)氣缸電磁閥下",        // OUT102
            "夾抓旋轉氣缸電磁閥出",             // OUT103
            "夾抓旋轉氣缸電磁閥閉",             // OUT104
            "夾抓氣缸夾位電磁閥",               // OUT105
            "夾爪氣缸開位電磁閥",               // OUT106
            "夾抓真空吸",                       // OUT107
            "(空)",                             // OUT108
            "出料移載氣缸電磁閥開",             // OUT109
            "出料移載氣缸電磁閥閉",             // OUT110
            "出料升降氣缸電磁閥上",             // OUT111
            "出料升降氣缸電磁閥下",             // OUT112

            // EM5107 (bits 0-15) = OUT113-OUT128 出料夾抓+包裝機
            "出料夾抓氣缸電磁閥夾",             // OUT113
            "出料夾抓氣缸電磁閥開",             // OUT114
            "(空)",                             // OUT115
            "(空)",                             // OUT116
            "(空)",                             // OUT117
            "(空)",                             // OUT118
            "通知包裝機有料信號",               // OUT119
            "通知包裝機Ready信號",              // OUT120
            "(空)",                             // OUT121
            "(空)",                             // OUT122
            "(空)",                             // OUT123
            "(空)",                             // OUT124
            "(空)",                             // OUT125
            "(空)",                             // OUT126
            "(空)",                             // OUT127
            "(空)",                             // OUT128
        };

        string[] emAddresses = { "EM5100", "EM5101", "EM5102", "EM5103", "EM5104", "EM5105", "EM5106", "EM5107" };

        // EM5100-EM5107 (128 個 OUT)
        for (int i = 0; i < 128; i++)
        {
            int wordIndex = i / 16;
            int bitIndex = i % 16;
            string address = emAddresses[wordIndex];
            int bitValue = 1 << bitIndex;

            OutputButtons.Add(new OutputButtonViewModel
            {
                OutNumber = i + 1,
                Name = outputNames[i],
                Address = address,
                BitValue = bitValue,
                IsOn = false,
                ToggleCommand = new RelayCommand(() => ToggleOutput(address, bitValue))
            });
        }
    }

    private void InitializeRobotInputIndicators()
    {
        // 24BJ8 M1251 氣嘴組裝 - Robot Input (IN00-IN24)
        var robotInputNames = new string[]
        {
            "蓋板夾持氣缸開位檢知",       // R1 IN00
            "蓋板夾持氣缸關位檢知",       // R1 IN01
            "蓋板下壓氣缸上位檢知",       // R1 IN02
            "蓋板下壓氣缸下位檢知",       // R1 IN03
            "氣嘴夾持氣缸開位檢知",       // R1 IN04
            "氣嘴夾持氣缸關位檢知",       // R1 IN05
            "氣嘴下壓氣缸上位檢知",       // R1 IN06
            "氣嘴下壓氣缸下位檢知",       // R1 IN07
            "(空)",                        // R1 IN08
            "(空)",                        // R1 IN09
            "(空)",                        // R1 IN10
            "(空)",                        // R1 IN11
            "(空)",                        // R1 IN12
            "(空)",                        // R1 IN13
            "(空)",                        // R1 IN14
            "(空)",                        // R1 IN15
            "(空)",                        // R1 IN16
            "(空)",                        // R1 IN17
            "(空)",                        // R1 IN18
            "(空)",                        // R1 IN19
            "(空)",                        // R1 IN20
            "(空)",                        // R1 IN21
            "(空)",                        // R1 IN22
            "(空)",                        // R1 IN23
            "(空)",                        // R1 IN24
        };

        for (int i = 0; i < robotInputNames.Length; i++)
        {
            RobotInputIndicators.Add(new InputIndicatorViewModel
            {
                InNumber = i + 1,
                Name = robotInputNames[i],
                IsOn = false
            });
        }
    }

    private void InitializeRobotOutputButtons()
    {
        // 24BJ8 M1251 氣嘴組裝 - Robot Output (OUT00-OUT15)
        var robotOutputNames = new string[]
        {
            "蓋板夾持氣缸開電磁閥",       // R1 OUT00
            "蓋板夾持氣缸關電磁閥",       // R1 OUT01
            "蓋板下壓氣缸上電磁閥",       // R1 OUT02
            "蓋板下壓氣缸下電磁閥",       // R1 OUT03
            "氣嘴夾持氣缸開電磁閥",       // R1 OUT04
            "氣嘴夾持氣缸關電磁閥",       // R1 OUT05
            "氣嘴下壓氣缸上電磁閥",       // R1 OUT06
            "氣嘴下壓氣缸下電磁閥",       // R1 OUT07
            "上視覺光源",                  // R1 OUT08
            "(空)",                        // R1 OUT09
            "(空)",                        // R1 OUT10
            "(空)",                        // R1 OUT11
            "(空)",                        // R1 OUT12
            "(空)",                        // R1 OUT13
            "(空)",                        // R1 OUT14
            "(空)",                        // R1 OUT15
        };

        for (int i = 0; i < robotOutputNames.Length; i++)
        {
            int outputNumber = i; // capture for closure
            RobotOutputButtons.Add(new OutputButtonViewModel
            {
                OutNumber = i + 1,
                Name = robotOutputNames[i],
                Address = "ROBOT",
                BitValue = i,
                IsOn = false,
                ToggleCommand = new RelayCommand(() => ToggleRobotOutput(outputNumber))
            });
        }
    }

    private void InitializeInputReadTimer()
    {
        _inputReadTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(500) // 每 500ms 讀取一次 IN 和 OUT 狀態
        };
        _inputReadTimer.Tick += async (s, e) =>
        {
            if (_plcController.IsConnected)
            {
                await RefreshInputValues();
                await RefreshOutputValues();
            }
            await RefreshRobotIoValues();
        };
    }

    [RelayCommand]
    private async Task ConnectAsync()
    {
        try
        {
            StatusText = "連接中...";
            StatusColor = "Black";

            var connected = await _plcController.ConnectAsync();
            if (connected)
            {
                IsConnected = true;
                StatusText = "已連接";
                StatusColor = "Green";
                AppendLog("✅ PLC連接成功");

                // 自動讀取當前狀態
                await RefreshDisplayValues();

                // 啟動 IN 狀態讀取計時器
                _inputReadTimer?.Start();
                AppendLog("🔄 開始定時讀取 IN 狀態");
            }
            else
            {
                StatusText = "連接失敗";
                StatusColor = "Red";
                AppendLog("❌ PLC連接失敗");
            }
        }
        catch (Exception ex)
        {
            AppendLog($"❌ 連接異常: {ex.Message}");
            StatusText = "連接異常";
            StatusColor = "Red";
        }
    }

    [RelayCommand]
    private async Task DisconnectAsync()
    {
        // 停止 IN 狀態讀取計時器
        _inputReadTimer?.Stop();

        await _plcController.DisconnectAsync();

        IsConnected = false;
        StatusText = "未連接";
        StatusColor = "Black";
        Em5100ValueText = "---";
        Em5101ValueText = "---";
        Em5000ValueText = "---";
        FeederAxisPositionText = "---";
        FeederAxisStatusColor = "#FFF3CD";

        // 重置所有 IN 燈號為灰色
        foreach (var indicator in InputIndicators)
        {
            indicator.IsOn = false;
        }

        AppendLog("🔌 PLC已斷開連接");
        AppendLog("⏹️ 停止讀取 IN 狀態");
    }

    private async void ToggleOutput(string address, int bitValue)
    {
        if (!_plcController.IsConnected)
        {
            AppendLog("⚠️ PLC未連接");
            return;
        }

        // 切換該位元的狀態
        var key = (address, bitValue);
        bool currentState = _buttonStates.GetValueOrDefault(key, false);
        bool newState = !currentState;

        _buttonStates[key] = newState;

        // 更新按鈕外觀
        var button = OutputButtons.FirstOrDefault(b => b.Address == address && b.BitValue == bitValue);
        if (button != null)
        {
            button.IsOn = newState;
        }

        // 計算新的累積值
        await UpdateAccumulatedValue(address);

        AppendLog($"🎯 {button?.Name} = {(newState ? "ON" : "OFF")}");
    }

    private async Task UpdateAccumulatedValue(string address)
    {
        // 計算該地址的累積值
        int accumulatedValue = 0;
        foreach (var kvp in _buttonStates)
        {
            if (kvp.Key.address == address && kvp.Value)
            {
                accumulatedValue |= kvp.Key.bitValue;
            }
        }

        // 更新內部記錄
        if (address == "EM5100")
        {
            _currentEm5100Value = accumulatedValue;
        }
        else if (address == "EM5101")
        {
            _currentEm5101Value = accumulatedValue;
        }
        else if (address == "EM5102")
        {
            _currentEm5102Value = accumulatedValue;
        }
        else if (address == "EM5103")
        {
            _currentEm5103Value = accumulatedValue;
        }
        else if (address == "EM5104")
        {
            _currentEm5104Value = accumulatedValue;
        }
        else if (address == "EM5105")
        {
            _currentEm5105Value = accumulatedValue;
        }
        else if (address == "EM5106")
        {
            _currentEm5106Value = accumulatedValue;
        }
        else if (address == "EM5107")
        {
            _currentEm5107Value = accumulatedValue;
        }

        // 寫入到 PLC
        if (_plcController.IsConnected)
        {
            var success = await _plcController.WriteEmWordAsync(address, (ushort)accumulatedValue);
            if (success)
            {
                AppendLog($"✅ {address} = 0x{accumulatedValue:X4} ({accumulatedValue})");
                await RefreshDisplayValues();
            }
            else
            {
                AppendLog($"❌ 寫入 {address} 失敗");
            }
        }
    }

    [RelayCommand]
    private async Task AllOffAsync()
    {
        if (!_plcController.IsConnected)
        {
            AppendLog("⚠️ PLC未連接");
            return;
        }

        // 清除所有按鈕狀態
        _buttonStates.Clear();
        _currentEm5100Value = 0;
        _currentEm5101Value = 0;
        _currentEm5102Value = 0;
        _currentEm5103Value = 0;
        _currentEm5104Value = 0;
        _currentEm5105Value = 0;
        _currentEm5106Value = 0;
        _currentEm5107Value = 0;

        // 重置所有按鈕外觀
        foreach (var button in OutputButtons)
        {
            button.IsOn = false;
        }

        // 寫入 0 到八個地址
        var success1 = await _plcController.WriteEmWordAsync("EM5100", 0);
        var success2 = await _plcController.WriteEmWordAsync("EM5101", 0);
        var success3 = await _plcController.WriteEmWordAsync("EM5102", 0);
        var success4 = await _plcController.WriteEmWordAsync("EM5103", 0);
        var success5 = await _plcController.WriteEmWordAsync("EM5104", 0);
        var success6 = await _plcController.WriteEmWordAsync("EM5105", 0);
        var success7 = await _plcController.WriteEmWordAsync("EM5106", 0);
        var success8 = await _plcController.WriteEmWordAsync("EM5107", 0);

        if (success1 && success2 && success3 && success4 && success5 && success6 && success7 && success8)
        {
            AppendLog("✅ 全部輸出已關閉");
            await RefreshDisplayValues();
        }
        else
        {
            AppendLog("❌ 全部關閉失敗");
        }
    }

    private async Task RefreshDisplayValues()
    {
        if (!_plcController.IsConnected) return;

        // 讀取 EM5100
        var result5100 = await _plcController.ReadEmWordAsync("EM5100");
        if (result5100.Success)
        {
            Em5100ValueText = $"0x{result5100.Value:X4} ({result5100.Value})";
        }

        // 讀取 EM5101
        var result5101 = await _plcController.ReadEmWordAsync("EM5101");
        if (result5101.Success)
        {
            Em5101ValueText = $"0x{result5101.Value:X4} ({result5101.Value})";
        }

        // 讀取 EM5000 (IN 狀態)
        await RefreshInputValues();
    }

    private async Task RefreshInputValues()
    {
        if (!_plcController.IsConnected) return;

        // 讀取 EM5000 (IN0-15)
        var result5000 = await _plcController.ReadEmWordHexStringAsync("EM5000");
        if (result5000.Success)
        {
            if (int.TryParse(result5000.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                Em5000ValueText = $"0x{actualHexValue}";
                UpdateInputIndicatorsFromHex(actualHexValue, 0); // 從 IN0 開始
            }
            else
            {
                Em5000ValueText = "---";
            }
        }

        // 讀取 EM5001 (IN16-31)
        var result5001 = await _plcController.ReadEmWordHexStringAsync("EM5001");
        if (result5001.Success)
        {
            if (int.TryParse(result5001.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateInputIndicatorsFromHex(actualHexValue, 16);
            }
        }

        // 讀取 EM5002 (IN32-47)
        var result5002 = await _plcController.ReadEmWordHexStringAsync("EM5002");
        if (result5002.Success)
        {
            if (int.TryParse(result5002.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateInputIndicatorsFromHex(actualHexValue, 32);
            }
        }

        // 讀取 EM5003 (IN48-63)
        var result5003 = await _plcController.ReadEmWordHexStringAsync("EM5003");
        if (result5003.Success)
        {
            if (int.TryParse(result5003.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateInputIndicatorsFromHex(actualHexValue, 48);
            }
        }

        // 讀取 EM5004 (IN64-79)
        var result5004 = await _plcController.ReadEmWordHexStringAsync("EM5004");
        if (result5004.Success)
        {
            if (int.TryParse(result5004.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateInputIndicatorsFromHex(actualHexValue, 64);
            }
        }

        // 讀取 EM5005 (IN80-95)
        var result5005 = await _plcController.ReadEmWordHexStringAsync("EM5005");
        if (result5005.Success)
        {
            if (int.TryParse(result5005.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateInputIndicatorsFromHex(actualHexValue, 80);
            }
        }

        // 讀取 EM5006 (IN96-111: 夾爪+出料移載)
        var result5006 = await _plcController.ReadEmWordHexStringAsync("EM5006");
        if (result5006.Success)
        {
            if (int.TryParse(result5006.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateInputIndicatorsFromHex(actualHexValue, 96);
            }
        }

        // 讀取 EM5007 (IN112-127: 出料夾抓+包裝機)
        var result5007 = await _plcController.ReadEmWordHexStringAsync("EM5007");
        if (result5007.Success)
        {
            if (int.TryParse(result5007.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateInputIndicatorsFromHex(actualHexValue, 112);
            }
        }
    }

    private void UpdateInputIndicatorsFromHex(string hexValue, int startInNumber, int maxBits = 16)
    {
        if (string.IsNullOrEmpty(hexValue)) return;

        // 補齊為 4 位數字
        hexValue = hexValue.PadLeft(4, '0');

        // 十六進制到二進制的查表轉換
        var hexToBinary = new Dictionary<char, string>
        {
            {'0', "0000"}, {'1', "0001"}, {'2', "0010"}, {'3', "0011"},
            {'4', "0100"}, {'5', "0101"}, {'6', "0110"}, {'7', "0111"},
            {'8', "1000"}, {'9', "1001"}, {'A', "1010"}, {'B', "1011"},
            {'C', "1100"}, {'D', "1101"}, {'E', "1110"}, {'F', "1111"}
        };

        var binaryString = "";
        foreach (var hexChar in hexValue.ToUpper())
        {
            if (hexToBinary.TryGetValue(hexChar, out string? binaryDigit))
            {
                binaryString += binaryDigit;
            }
        }

        // 從二進制字串直接檢查每個位元（右到左，對應相應的IN編號）
        for (int bit = 0; bit < maxBits && bit < binaryString.Length; bit++)
        {
            int binaryIndex = binaryString.Length - 1 - bit;
            bool isOn = binaryIndex >= 0 && binaryString[binaryIndex] == '1';
            int inNumber = startInNumber + bit + 1; // UI中的IN編號 (1-based)

            if (inNumber <= 128 && inNumber >= 1)
            {
                var indicator = InputIndicators[inNumber - 1];
                if (indicator.IsOn != isOn)
                {
                    indicator.IsOn = isOn;
                }
            }
        }
    }

    private async Task RefreshOutputValues()
    {
        if (!_plcController.IsConnected) return;

        // 讀取 EM5100 (OUT0-15)
        var result5100 = await _plcController.ReadEmWordHexStringAsync("EM5100");
        if (result5100.Success)
        {
            if (int.TryParse(result5100.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 0);
            }
        }

        // 讀取 EM5101 (OUT16-31)
        var result5101 = await _plcController.ReadEmWordHexStringAsync("EM5101");
        if (result5101.Success)
        {
            if (int.TryParse(result5101.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 16);
            }
        }

        // 讀取 EM5102 (OUT32-47)
        var result5102 = await _plcController.ReadEmWordHexStringAsync("EM5102");
        if (result5102.Success)
        {
            if (int.TryParse(result5102.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 32);
            }
        }

        // 讀取 EM5103 (OUT48-63)
        var result5103 = await _plcController.ReadEmWordHexStringAsync("EM5103");
        if (result5103.Success)
        {
            if (int.TryParse(result5103.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 48);
            }
        }

        // 讀取 EM5104 (OUT64-79)
        var result5104 = await _plcController.ReadEmWordHexStringAsync("EM5104");
        if (result5104.Success)
        {
            if (int.TryParse(result5104.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 64);
            }
        }

        // 讀取 EM5105 (OUT80-95)
        var result5105 = await _plcController.ReadEmWordHexStringAsync("EM5105");
        if (result5105.Success)
        {
            if (int.TryParse(result5105.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 80);
            }
        }

        // 讀取 EM5106 (OUT96-111: 夾爪+出料移載)
        var result5106 = await _plcController.ReadEmWordHexStringAsync("EM5106");
        if (result5106.Success)
        {
            if (int.TryParse(result5106.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 96);
            }
        }

        // 讀取 EM5107 (OUT112-127: 出料夾抓+包裝機)
        var result5107 = await _plcController.ReadEmWordHexStringAsync("EM5107");
        if (result5107.Success)
        {
            if (int.TryParse(result5107.HexValue, out int decimalValue))
            {
                string actualHexValue = decimalValue.ToString("X4");
                UpdateOutputButtonsFromHex(actualHexValue, 112);
            }
        }
    }

    private void UpdateOutputButtonsFromHex(string hexValue, int startOutNumber, int maxBits = 16)
    {
        if (string.IsNullOrEmpty(hexValue)) return;

        // 補齊為 4 位數字
        hexValue = hexValue.PadLeft(4, '0');

        // 十六進制到二進制的查表轉換
        var hexToBinary = new Dictionary<char, string>
        {
            {'0', "0000"}, {'1', "0001"}, {'2', "0010"}, {'3', "0011"},
            {'4', "0100"}, {'5', "0101"}, {'6', "0110"}, {'7', "0111"},
            {'8', "1000"}, {'9', "1001"}, {'A', "1010"}, {'B', "1011"},
            {'C', "1100"}, {'D', "1101"}, {'E', "1110"}, {'F', "1111"}
        };

        var binaryString = "";
        foreach (var hexChar in hexValue.ToUpper())
        {
            if (hexToBinary.TryGetValue(hexChar, out string? binaryDigit))
            {
                binaryString += binaryDigit;
            }
        }

        // 從二進制字串直接檢查每個位元（右到左，對應相應的OUT編號）
        for (int bit = 0; bit < maxBits && bit < binaryString.Length; bit++)
        {
            int binaryIndex = binaryString.Length - 1 - bit;
            bool isOn = binaryIndex >= 0 && binaryString[binaryIndex] == '1';
            int outNumber = startOutNumber + bit; // 0-based index

            if (outNumber < OutputButtons.Count)
            {
                var button = OutputButtons[outNumber];
                if (button.IsOn != isOn)
                {
                    button.IsOn = isOn;
                }
            }
        }
    }

    private void AppendLog(string message)
    {
        System.Windows.Application.Current?.Dispatcher.Invoke(() =>
        {
            var timestamp = DateTime.Now.ToString("HH:mm:ss.fff");
            LogMessages.Insert(0, $"[{timestamp}] {message}");

            // 限制日誌數量（保持最新100條）
            while (LogMessages.Count > 100)
            {
                LogMessages.RemoveAt(LogMessages.Count - 1);
            }
        });
    }

    // ===================== Robot IO 方法 =====================

    private async Task RefreshRobotIoValues()
    {
        if (_robotController == null) return;

        // Read robot inputs
        for (int i = 0; i < RobotInputIndicators.Count; i++)
        {
            var result = await _robotController.GetInputAsync(i);
            if (result.IsSuccess)
            {
                var indicator = RobotInputIndicators[i];
                if (indicator.IsOn != result.Data)
                    indicator.IsOn = result.Data;
            }
        }
    }

    private async void ToggleRobotOutput(int outputNumber)
    {
        if (_robotController == null)
        {
            AppendLog("⚠️ Robot 未連接");
            return;
        }

        var button = RobotOutputButtons.FirstOrDefault(b => b.OutNumber == outputNumber + 1);
        if (button == null) return;

        bool newState = !button.IsOn;
        var result = await _robotController.SetOutputAsync(outputNumber, newState);
        if (result.IsSuccess)
        {
            button.IsOn = newState;
            AppendLog($"🤖 Robot OUT{outputNumber} ({button.Name}) = {(newState ? "ON" : "OFF")}");
        }
        else
        {
            AppendLog($"❌ Robot OUT{outputNumber} 設置失敗: {result.Message}");
        }
    }

    // ===================== 公開方法供外部調用 =====================

    /// <summary>
    /// 設置單個 OUTPUT，使用 IO 表的狀態管理機制
    /// </summary>
    public async Task<bool> SetOutputAsync(int outNumber, bool value)
    {
        if (!_plcController.IsConnected)
        {
            AppendLog($"⚠️ PLC未連接，無法設置 OUT{outNumber}");
            return false;
        }

        try
        {
            // OUT 編號從 1 開始，對應 index 從 0 開始
            int outIndex = outNumber - 1;

            if (outIndex < 0 || outIndex >= 128)
            {
                AppendLog($"❌ OUT{outNumber} 編號超出範圍 (1-128)");
                return false;
            }

            // 從 OutputButtons 獲取對應的地址和位元值
            var button = OutputButtons[outIndex];
            string address = button.Address;
            int bitValue = button.BitValue;

            // 先讀取 PLC 當前狀態，確認是否真的需要改變
            var readResult = await _plcController.ReadEmWordHexStringAsync(address);
            if (!readResult.Success)
            {
                AppendLog($"⚠️ 無法讀取 {address} 當前狀態");
                return false;
            }

            // 解析當前值並檢查該位元的狀態（與顯示邏輯一致：HexValue 是十進制字串）
            if (int.TryParse(readResult.HexValue, out int decimalFromPlc))
            {
                // 先轉為 hex 字串，再轉回 int（與 RefreshOutputValues 邏輯一致）
                string actualHexValue = decimalFromPlc.ToString("X4");
                int currentValue = Convert.ToInt32(actualHexValue, 16);
                bool currentBitState = (currentValue & bitValue) != 0;

                // 如果狀態已經是目標狀態，不需要再寫入
                if (currentBitState == value)
                {
                    AppendLog($"ℹ️ OUT{outNumber} ({button.Name}) 已經是 {(value ? "ON" : "OFF")} 狀態，跳過寫入");
                    // 更新按鈕外觀和內部狀態以保持同步
                    button.IsOn = value;
                    var key = (address, bitValue);
                    _buttonStates[key] = value;
                    return true;
                }
            }

            // 狀態需要改變，更新狀態字典
            var stateKey = (address, bitValue);
            _buttonStates[stateKey] = value;

            // 更新按鈕外觀
            button.IsOn = value;

            // 計算新的累積值並寫入 PLC
            await UpdateAccumulatedValue(address);

            AppendLog($"🎯 OUT{outNumber} ({button.Name}) = {(value ? "ON" : "OFF")}");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, $"設置 OUT{outNumber} 時發生異常");
            AppendLog($"❌ 設置 OUT{outNumber} 異常: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// 讀取單個 INPUT 狀態
    /// </summary>
    public async Task<bool> GetInputAsync(int inNumber)
    {
        if (!_plcController.IsConnected)
        {
            return false;
        }

        try
        {
            // IN 編號從 1 開始，對應 index 從 0 開始
            int inIndex = inNumber - 1;

            if (inIndex < 0 || inIndex >= 128)
            {
                return false;
            }

            // IN 1-128 對應 EM5000-EM5007
            int wordIndex = inIndex / 16;
            int bitPosition = inIndex % 16;
            string address = $"EM{5000 + wordIndex}";

            // 讀取值
            var readResult = await _plcController.ReadEmWordHexStringAsync(address);
            if (!readResult.Success)
            {
                return false;
            }

            // 與 RefreshInputValues 保持一致：HexValue 實際上是十進制字串，需要先解析為十進制再轉 hex
            if (int.TryParse(readResult.HexValue, out int decimalValue))
            {
                // 與顯示邏輯一致：decimalValue 是十進制，轉為 hex 後檢查位元
                string actualHexValue = decimalValue.ToString("X4");
                int hexNumber = Convert.ToInt32(actualHexValue, 16);
                int bitValue = 1 << bitPosition;
                return (hexNumber & bitValue) != 0;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }
}

// IN 狀態指示器視圖模型
public partial class InputIndicatorViewModel : ObservableObject
{
    [ObservableProperty]
    private int _inNumber;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private bool _isOn;
}

// OUT 按鈕視圖模型
public partial class OutputButtonViewModel : ObservableObject
{
    [ObservableProperty]
    private int _outNumber;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private string _address = string.Empty;

    [ObservableProperty]
    private int _bitValue;

    [ObservableProperty]
    private bool _isOn;

    public ICommand? ToggleCommand { get; set; }
}
