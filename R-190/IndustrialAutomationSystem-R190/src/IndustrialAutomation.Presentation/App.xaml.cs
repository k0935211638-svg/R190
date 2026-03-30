using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using IndustrialAutomation.InterfaceAdapters.ViewModels;

namespace IndustrialAutomation.Presentation;

public partial class App : System.Windows.Application
{
    private IHost? _host;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 配置服務
        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                // 配置日誌
                services.AddLogging(builder =>
                {
                    builder.AddConsole();
                    builder.SetMinimumLevel(LogLevel.Information);
                });

                // 註冊ViewModels  
                services.AddSingleton<NavigationViewModel>();
                services.AddSingleton<DashboardPageViewModel>();
                services.AddSingleton<RobotControlPageViewModel>();
                services.AddSingleton<SettingsPageViewModel>();
            })
            .Build();

        // 創建並顯示主視窗
        var navigationViewModel = _host.Services.GetRequiredService<NavigationViewModel>();
        var mainWindow = new MainWindow(navigationViewModel);
        
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        base.OnExit(e);
    }
}