using System;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RCAPINet;

namespace IndustrialAutomation.Infrastructure.Services;

public class WindowService : IWindowService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IEpsonRobotController _robotController;
    private readonly ILogger<WindowService> _logger;

    public WindowService(IServiceProvider serviceProvider, IEpsonRobotController robotController, ILogger<WindowService> logger)
    {
        _serviceProvider = serviceProvider;
        _robotController = robotController;
        _logger = logger;
    }

    public void ShowManualControlWindow()
    {
        _logger.LogInformation("手動控制現在整合在主界面中，請使用導航功能");
    }

    public void ShowEpsonIoMonitor()
    {
        try
        {
            if (!_robotController.IsConnected)
            {
                _logger.LogWarning("機械手臂未連接，無法開啟 I/O 監視器");
                return;
            }

            // 透過 RC+ API 開啟 EPSON I/O 監視器視窗
            var spel = new Spel();
            spel.ShowWindow(SpelWindows.IOMonitor);
            _logger.LogInformation("EPSON I/O 監視器視窗已開啟");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "開啟 EPSON I/O 監視器時發生異常");
        }
    }

    public void ShowEpsonTaskManager()
    {
        try
        {
            if (!_robotController.IsConnected)
            {
                _logger.LogWarning("機械手臂未連接，無法開啟任務管理器");
                return;
            }

            // 透過 RC+ API 開啟 EPSON 任務管理器視窗
            var spel = new Spel();
            spel.ShowWindow(SpelWindows.TaskManager);
            _logger.LogInformation("EPSON 任務管理器視窗已開啟");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "開啟 EPSON 任務管理器時發生異常");
        }
    }

    public void ShowEpsonSimulator()
    {
        try
        {
            // 模擬器可以在未連接的情況下開啟
            var spel = new Spel();
            spel.ShowWindow(SpelWindows.Simulator);
            _logger.LogInformation("EPSON 模擬器視窗已開啟");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "開啟 EPSON 模擬器時發生異常");
        }
    }
}