using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using IndustrialAutomation.Infrastructure.Controllers;

namespace IndustrialAutomation;

public class EpsonRC70TestRunner
{
    private static async Task Main(string[] args)
    {
        Console.WriteLine("======================================");
        Console.WriteLine("    Epson RC70 項目對接測試工具");
        Console.WriteLine("======================================");
        Console.WriteLine();

        // 設置日誌
        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
        });

        var serviceProvider = services.BuildServiceProvider();
        var logger = serviceProvider.GetRequiredService<ILogger<EpsonRC70SimulationTester>>();

        // 項目配置
        const string PROJECT_PATH = @"C:\EpsonRC70\projects\3AxisScrewZINVERT2023100";
        const string SERVER_IP = "192.168.0.100";

        Console.WriteLine($"項目路徑: {PROJECT_PATH}");
        Console.WriteLine($"服務器IP: {SERVER_IP}");
        Console.WriteLine();

        using var tester = new EpsonRC70SimulationTester(logger);

        try
        {
            // 檢查項目路徑
            if (!System.IO.Directory.Exists(PROJECT_PATH))
            {
                Console.WriteLine($"❌ 錯誤: 項目路徑不存在 {PROJECT_PATH}");
                Console.WriteLine("請確認:");
                Console.WriteLine("1. Epson RC70 軟體已安裝");
                Console.WriteLine("2. 3AxisScrewZINVERT2023100 項目存在");
                Console.WriteLine("3. 路徑正確");
                return;
            }

            Console.WriteLine("✅ 項目路徑存在，開始執行測試...");
            Console.WriteLine();

            // 執行綜合測試
            var result = await tester.RunComprehensiveTestAsync(PROJECT_PATH, SERVER_IP);

            // 顯示測試結果
            if (result.IsSuccess)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine("🎉 測試完成 - 成功");
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("⚠️  測試完成 - 部分失敗");
            }
            
            Console.ResetColor();
            Console.WriteLine();
            Console.WriteLine("測試報告:");
            Console.WriteLine("==================");
            Console.WriteLine(result.Message);

        }
        catch (Exception ex)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"❌ 測試執行失敗: {ex.Message}");
            Console.ResetColor();
            
            if (ex.InnerException != null)
            {
                Console.WriteLine($"詳細錯誤: {ex.InnerException.Message}");
            }
        }

        Console.WriteLine();
        Console.WriteLine("測試說明:");
        Console.WriteLine("==================");
        Console.WriteLine("1. 連接測試: 檢查項目文件結構和網路連接");
        Console.WriteLine("2. 基本命令測試: 測試讀取位置、關節角度、設置速度等命令");
        Console.WriteLine("3. 位置控制測試: 測試機器人移動和位置控制功能");
        Console.WriteLine("4. IO控制測試: 測試輸入輸出控制和狀態讀取");
        Console.WriteLine("5. 螺絲作業測試: 測試完整的螺絲拾取和放置流程");
        Console.WriteLine("6. 安全功能測試: 測試SFree和SLock等安全功能");
        Console.WriteLine();
        Console.WriteLine("注意:");
        Console.WriteLine("- 在沒有實際硬體連接的情況下，網路連接測試會失敗，這是正常的");
        Console.WriteLine("- 項目文件結構檢查通過即表示基本對接能力正常");
        Console.WriteLine("- 完整功能測試需要在有實際RC70控制器的環境中進行");
        
        Console.WriteLine();
        Console.WriteLine("按任意鍵退出...");
        Console.ReadKey();
    }
}