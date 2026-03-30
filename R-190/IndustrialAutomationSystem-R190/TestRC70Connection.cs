using System;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== RC70 連線測試工具 ===");
        Console.WriteLine();
        
        // 測試網路連通性
        Console.WriteLine("步驟1: 測試網路連通性...");
        await TestPing();
        
        // 測試TCP連線
        Console.WriteLine("\n步驟2: 測試TCP連線到 192.168.0.100:202...");
        await TestTcpConnection();
        
        Console.WriteLine("\n按任意鍵結束...");
        Console.ReadKey();
    }
    
    static async Task TestPing()
    {
        try
        {
            using (var client = new TcpClient())
            {
                // 簡單的連線測試代替ping
                var connectTask = client.ConnectAsync("192.168.0.100", 202);
                if (await Task.WhenAny(connectTask, Task.Delay(5000)) == connectTask)
                {
                    if (client.Connected)
                    {
                        Console.WriteLine("✓ 網路連通 - RC70可達");
                        client.Close();
                    }
                    else
                    {
                        Console.WriteLine("✗ 網路不通 - 無法連接到RC70");
                    }
                }
                else
                {
                    Console.WriteLine("✗ 網路不通 - 連線超時");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ 網路不通 - {ex.Message}");
        }
    }
    
    static async Task TestTcpConnection()
    {
        try
        {
            using (var client = new TcpClient())
            {
                Console.WriteLine("正在連線到 192.168.0.100:202...");
                await client.ConnectAsync("192.168.0.100", 202);
                
                if (client.Connected)
                {
                    Console.WriteLine("✓ TCP連線成功！");
                    
                    var stream = client.GetStream();
                    
                    // 等待RC70的初始回應
                    await Task.Delay(1000);
                    if (stream.DataAvailable)
                    {
                        byte[] buffer = new byte[1024];
                        int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                        string response = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                        Console.WriteLine($"RC70回應: {response}");
                    }
                    
                    // 測試傳送簡單命令
                    Console.WriteLine("發送測試命令: readposition");
                    string command = "readposition,,,,,,\r\n";
                    byte[] data = Encoding.ASCII.GetBytes(command);
                    await stream.WriteAsync(data, 0, data.Length);
                    await stream.FlushAsync();
                    
                    // 等待回應
                    await Task.Delay(2000);
                    if (stream.DataAvailable)
                    {
                        byte[] buffer = new byte[1024];
                        int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                        string response = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                        Console.WriteLine($"✓ 命令回應: {response}");
                    }
                    else
                    {
                        Console.WriteLine("⚠ 未收到命令回應");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ TCP連線失敗: {ex.Message}");
            Console.WriteLine("\n可能的問題:");
            Console.WriteLine("1. RC70未運行或IP不是192.168.0.100");
            Console.WriteLine("2. PC網路未設定為192.168.0.101");
            Console.WriteLine("3. 防火牆阻擋端口202");
            Console.WriteLine("4. 網路線未連接");
        }
    }
}