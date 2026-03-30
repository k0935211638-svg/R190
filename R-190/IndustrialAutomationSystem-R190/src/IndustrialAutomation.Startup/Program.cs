using System;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.UseCases;
using IndustrialAutomation.Application.Services;
using IndustrialAutomation.Infrastructure.Controllers;
using IndustrialAutomation.Infrastructure.Services;
using IndustrialAutomation.InterfaceAdapters.ViewModels;
using IndustrialAutomation.Presentation;
using Microsoft.Extensions.Options;
using ToroTech.DevicePack.KeyenceMotion;

namespace IndustrialAutomation.Startup;

public class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var host = CreateHostBuilder(args).Build();

        // 設置全局服務定位器
        ServiceLocator.SetServiceProvider(host.Services);

        var app = new System.Windows.Application();

        var navigationViewModel = host.Services.GetRequiredService<NavigationViewModel>();
        var mainWindow = new MainWindow(navigationViewModel);
        app.MainWindow = mainWindow;

        // 啟用自動連線邏輯
        _ = Task.Run(async () =>
        {
            try
            {
                var logger = host.Services.GetRequiredService<ILogger<Program>>();
                var connectionService = host.Services.GetRequiredService<IndustrialAutomation.Application.Services.RobotConnectionService>();
                var configuration = host.Services.GetRequiredService<IConfiguration>();

                var autoConnect = configuration.GetValue<bool>("DeviceSettings:EpsonRobot:AutoConnect", true);
                if (!autoConnect)
                {
                    logger.LogInformation("自動連線已停用 (AutoConnect=false)");
                    return;
                }

                logger.LogInformation("應用程式啟動 - 開始自動連線RC70 (雙通道)...");
                await Task.Delay(2000); // 等待UI完全載入

                // 步驟 1：先連接 Background (#203 Port 57010)
                logger.LogInformation("步驟1: 連接 Background TCP Server (Port 57010)...");
                var bgSuccess = await connectionService.ConnectAsync();

                if (!bgSuccess)
                {
                    logger.LogWarning("RC70 Background 連線失敗 (Port 57010)，請確認：");
                    logger.LogWarning("1. RC70 控制器已開機");
                    logger.LogWarning("2. 網路連線正常 (IP: 192.168.0.100)");
                    logger.LogWarning("3. RC port #203 設定為 57010");
                    logger.LogWarning("4. Background.prg BgMain 已在 BG task 中執行");
                    return;
                }

                logger.LogInformation("RC70 Background 連線成功 (Port 57010)");

                // 步驟 2：透過 #203 發送 Main_Program_Start 啟動前景程式
                logger.LogInformation("步驟2: 發送 Main_Program_Start 啟動前景程式...");
                var startResult = await connectionService.StartMainProgramAsync();

                if (!startResult)
                {
                    logger.LogWarning("啟動前景程式失敗，無法開啟 #202 Server");
                    logger.LogWarning("請確認 Background.prg 中 Main_Program_Start 命令處理正確");
                    return;
                }

                logger.LogInformation("前景程式已啟動，等待 #202 Server 初始化...");
                await Task.Delay(1000); // 等待前景程式初始化 TCP Server

                // 步驟 3：連接 Foreground (#202 Port 57020)
                logger.LogInformation("步驟3: 連接 Foreground TCP Server (Port 57020)...");
                var fgSuccess = await connectionService.ConnectForegroundAsync();

                if (fgSuccess)
                {
                    logger.LogInformation("RC70 Foreground 連線成功 (Port 57020)");

                    // 檢查是否需要自動啟動馬達
                    var autoMotorOn = configuration.GetValue<bool>("DeviceSettings:EpsonRobot:AutoMotorOn", false);
                    if (autoMotorOn)
                    {
                        logger.LogInformation("步驟4: 透過 TCP 啟動馬達 (Set_Motor_ON)...");
                        var motorSuccess = await connectionService.MotorOnAsync();
                        if (motorSuccess)
                        {
                            logger.LogInformation("馬達已啟動 (TCP #202)");
                        }
                        else
                        {
                            logger.LogWarning("馬達啟動失敗");
                        }
                    }
                }
                else
                {
                    logger.LogWarning("RC70 Foreground 連線失敗 (Port 57020)，請確認：");
                    logger.LogWarning("1. 控制器上 main 程式是否已自動運行");
                    logger.LogWarning("2. RC port #202 設定為 57020");
                    logger.LogWarning("3. Foreground.prg 的 TCP Server 是否已啟動");
                }

                logger.LogInformation("連線狀態: Background={BgOk}, Foreground={FgOk}", bgSuccess, fgSuccess);
            }
            catch (Exception ex)
            {
                var logger = host.Services.GetRequiredService<ILogger<Program>>();
                logger.LogError(ex, "RC70自動連線時發生異常");
            }
        });
        
        mainWindow.Show();
        app.Run();
    }

    private static IHostBuilder CreateHostBuilder(string[] args) =>
        Host.CreateDefaultBuilder(args)
            .ConfigureAppConfiguration((context, config) =>
            {
                config.AddJsonFile("appsettings.json", optional: true, reloadOnChange: true);
            })
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddConsole();
                logging.AddDebug();
                logging.SetMinimumLevel(LogLevel.Information);
            })
            .ConfigureServices((context, services) =>
            {
                ConfigureServices(services);
            });

    private static void ConfigureServices(IServiceCollection services)
    {
        // 設備控制器
        services.AddSingleton<IRobotActionClient, EpsonForegroundClient>(); // Port 57020 (#202) — 動作指令/自訂函式
        // EpsonRC70TcpController 連 Port 57010 (#203) Background.prg — IO/狀態/點位
        // 注入 IRobotActionClient 以便將 Motor/Move/Jog 委派給 Foreground.prg
        services.AddSingleton<IEpsonRobotController>(sp =>
        {
            var config = sp.GetRequiredService<IConfiguration>();
            var logger = sp.GetRequiredService<ILogger<EpsonRC70TcpController>>();
            var actionClient = sp.GetRequiredService<IRobotActionClient>();
            return new EpsonRC70TcpController(config, logger, actionClient);
        });
        services.AddSingleton<EpsonRC70ApiController>(); // 保留API控制器作為備用
        services.AddSingleton<EpsonRobotController>(); // 保留原始控制器作為備用
        services.AddSingleton<IPlcController, KeyencePlcController>();
        services.AddSingleton<SimplePlcController>(); // PLC IO控制器 (IP: 192.168.10.108)

        // === 旋轉台軸卡控制（Keyence KV-XH16EC via MC function blocks）===
        // 共用 SimplePlcController 的 TCP 連線，軸卡 EM 區段（EM1000-3600）與 IO（EM5000-5105）不衝突
        services.AddSingleton<KeyenceMotionController>(sp =>
        {
            var plc = sp.GetRequiredService<SimplePlcController>();
            var motionOptions = new KeyenceMotionOptions
            {
                AxisCount = 1,
                PollingIntervalMs = 50,
                PulsePerMm = 100.0,
                // MC function block EM 位址使用預設值：
                // MC_Power: EM1000, MC_MoveAbsolute: EM2000, MC_GetStatus: EM2800, MC_Home: EM3600
                AxisParameters = new System.Collections.Generic.List<AxisParameterConfig>
                {
                    new AxisParameterConfig
                    {
                        AxisNumber = 1,
                        AxisName = "旋轉台",
                        HomeMode = 1,
                        HomeStartSpeed = 10000,
                        HomeCreepSpeed = 10000,
                        HomeOpSpeed = 8000,
                        AccDecTime = 5000,
                        DefaultSpeed = 10000,
                        JogSpeed = 5000,
                        HomeSpeed = 8000,
                        AccelerationTime = 200,
                        DecelerationTime = 200,
                        Enabled = true
                    }
                }
            };
            return new KeyenceMotionController(
                sp.GetRequiredService<ILogger<KeyenceMotionController>>(),
                sp.GetRequiredService<ILogger<PlcPollingService>>(),
                Options.Create(motionOptions),
                plc.SendCommandAsync,   // 共用 TCP 連線
                () => plc.IsConnected   // 共用連線狀態
            );
        });
        services.AddSingleton<IRotationTableService, RotationTableService>();

        services.AddSingleton<IIoHelper, IoHelper>();
        services.AddSingleton<IMotionHelper, MotionHelper>();
        
        // BBU相關服務
        services.AddSingleton<BbuXlsxReader>();
        services.AddSingleton<IBbuService, BbuService>();
        services.AddSingleton<BbuController>();

        // 安全監控服務（UL認證安全聯鎖機制）
        services.AddSingleton<SafetyMonitorService>();

        // 應用程序設定服務
        services.AddSingleton<AppSettingsService>();

        // 設定管理服務
        services.AddSingleton<IDeviceSettingsService, DeviceSettingsService>();
        services.AddSingleton<IWindowService, WindowService>();
        
        // UseCase 服務
        services.AddTransient<WorkflowExecutionUseCase>();
        services.AddTransient<DeviceManagementUseCase>();
        services.AddTransient<BbuManagementUseCase>();

        // 連接狀態服務
        services.AddSingleton<IndustrialAutomation.Application.Services.RobotConnectionService>();

        // IoControlPageViewModel 需要顯式注入 RobotConnectionService 和 IEpsonRobotController 以支援手臂 IO 控制
        // 手臂 IO 透過 Background.prg (Port 57010) 的 Get_IO_Input / Set_Output 命令
        // 同時實現 IPlcIoService 供自動流程使用，確保 IO 觸發方法一致
        services.AddSingleton<IoControlPageViewModel>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<IoControlPageViewModel>>();
            var plcController = sp.GetRequiredService<SimplePlcController>();
            var robotConnectionService = sp.GetRequiredService<IndustrialAutomation.Application.Services.RobotConnectionService>();
            var robotController = sp.GetRequiredService<IEpsonRobotController>();
            // 手臂 IO 透過 EpsonRC70TcpController (Background.prg TCP 命令) 進行
            return new IoControlPageViewModel(logger, plcController, robotConnectionService, robotController);
        });
        // IPlcIoService 使用同一個 IoControlPageViewModel 實例，確保自動流程與 IO 頁面使用相同的觸發方法
        services.AddSingleton<IPlcIoService>(sp => sp.GetRequiredService<IoControlPageViewModel>());

        // 視覺服務（Eye-in-Hand, LabVIEW TCP）
        services.AddSingleton<IVisionTcpClient, VisionTcpClient>();
        services.AddSingleton<IVisionService, VisionService>();

        // 24BJ8 主流程服務（BatteryStationService 依賴 IPlcIoService，需要在其後註冊）
        services.AddSingleton<IScrewingStationService, ScrewingStationService>();
        services.AddSingleton<IBatteryStationService, BatteryStationService>();
        services.AddSingleton<IRobotStationService, RobotStationService>();
        // ErrorHandlerService 需要 IPlcIoService 來控制紅燈和蜂鳴器
        services.AddSingleton<IErrorHandlerService>(sp =>
        {
            var logger = sp.GetRequiredService<ILogger<ErrorHandlerService>>();
            var ioService = sp.GetRequiredService<IPlcIoService>();
            return new ErrorHandlerService(logger, ioService);
        });
        services.AddSingleton<IMainProcessService, MainProcessService>();

        // ViewModels
        services.AddTransient<DeviceSettingsViewModel>();
        services.AddTransient<MainViewModel>();
        // DashboardPageViewModel 使用 Singleton 避免重複訂閱事件導致錯誤視窗重複跳出
        services.AddSingleton<DashboardPageViewModel>(sp =>
        {
            var deviceManagement = sp.GetService<DeviceManagementUseCase>();
            var robotController = sp.GetService<IEpsonRobotController>();
            var mainProcess = sp.GetService<IMainProcessService>();
            var errorHandler = sp.GetService<IErrorHandlerService>();
            var logger = sp.GetService<ILogger<DashboardPageViewModel>>();
            var visionService = sp.GetService<IVisionService>();
            var robotStation = sp.GetService<IRobotStationService>();
            return new DashboardPageViewModel(deviceManagement, robotController, mainProcess, errorHandler, logger, visionService, robotStation);
        });
        services.AddSingleton<NavigationViewModel>();  // 改為 Singleton 以便在多個地方共享
        services.AddTransient<RobotControlPageViewModel>(sp =>
        {
            var connectionService = sp.GetRequiredService<IndustrialAutomation.Application.Services.RobotConnectionService>();
            var ioControl = sp.GetRequiredService<IoControlPageViewModel>();
            var logger = sp.GetRequiredService<ILogger<RobotControlPageViewModel>>();
            var navigation = sp.GetRequiredService<NavigationViewModel>();
            return new RobotControlPageViewModel(connectionService, ioControl, logger, navigation);
        });
        services.AddTransient<SettingsPageViewModel>();
        services.AddTransient<IoControlViewModel>();
        services.AddSingleton<RotationTableViewModel>();
        // Views
        services.AddTransient<MainWindow>();
        
        services.AddLogging();
    }
}