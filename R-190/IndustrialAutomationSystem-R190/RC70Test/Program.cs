using System;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

class Program
{
    static async Task Main(string[] args)
    {
        Console.WriteLine("=== RC70 連線測試工具 ===");
        Console.WriteLine("已確認:");
        Console.WriteLine("- RC70程式顯示: Main server port 202 opened successfully");
        Console.WriteLine("- PING 192.168.0.100 成功");
        Console.WriteLine();
        
        // 測試多個端口
        await TestMultiplePorts();
        
        // 測試TCP連線
        Console.WriteLine("\n詳細TCP連線測試到 192.168.0.100:202...");
        await TestTcpConnection();
        
        Console.WriteLine("\n測試完成。");
    }
    
    static async Task TestTcpConnection()
    {
        try
        {
            using (var client = new TcpClient())
            {
                Console.WriteLine("正在連線到 192.168.0.100:202...");
                
                // 設定連線超時
                var connectTask = client.ConnectAsync("192.168.0.100", 202);
                var timeoutTask = Task.Delay(10000); // 10秒超時
                
                var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                
                if (completedTask == timeoutTask)
                {
                    Console.WriteLine("✗ 連線超時 - 10秒內無法連接到192.168.0.100:202");
                    Console.WriteLine("這表示網路不通或RC70未開啟網路服務");
                    return;
                }
                
                await connectTask; // 確保獲取任何連線例外
                
                if (client.Connected)
                {
                    Console.WriteLine("✓ TCP連線成功！");
                    
                    var stream = client.GetStream();
                    
                    // 等待RC70的初始回應
                    await Task.Delay(2000);
                    if (stream.DataAvailable)
                    {
                        byte[] buffer = new byte[1024];
                        int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                        string response = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                        Console.WriteLine($"RC70初始回應: {response.Trim()}");
                    }
                    else
                    {
                        Console.WriteLine("未收到RC70初始回應");
                    }
                    
                    // 測試傳送簡單命令
                    Console.WriteLine("\n發送測試命令: readposition");
                    string command = "readposition,,,,,,\r\n";
                    byte[] data = Encoding.ASCII.GetBytes(command);
                    await stream.WriteAsync(data, 0, data.Length);
                    await stream.FlushAsync();
                    
                    // 等待回應
                    await Task.Delay(3000);
                    if (stream.DataAvailable)
                    {
                        byte[] buffer = new byte[1024];
                        int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                        string response = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                        Console.WriteLine($"✓ 命令回應: {response.Trim()}");
                        
                        if (response.Contains("readposition_ok"))
                        {
                            Console.WriteLine("✓ RC70回應正常！軸頁面控制應該可以使用");
                        }
                    }
                    else
                    {
                        Console.WriteLine("⚠ 未收到命令回應 - 可能RC70程式未正確運行");
                    }
                    
                    // 測試軸控制命令
                    Console.WriteLine("\n發送軸控制測試命令: rjoint");
                    command = "rjoint,,,,,,\r\n";
                    data = Encoding.ASCII.GetBytes(command);
                    await stream.WriteAsync(data, 0, data.Length);
                    await stream.FlushAsync();
                    
                    await Task.Delay(3000);
                    if (stream.DataAvailable)
                    {
                        byte[] buffer = new byte[1024];
                        int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                        string response = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                        Console.WriteLine($"✓ 軸角度回應: {response.Trim()}");
                    }
                }
                else
                {
                    Console.WriteLine("✗ TCP連線失敗");
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"✗ TCP連線失敗: {ex.Message}");
            Console.WriteLine("\n可能的問題:");
            Console.WriteLine("1. RC70未運行Main.prg程式");
            Console.WriteLine("2. RC70的IP不是192.168.0.100");
            Console.WriteLine("3. PC網路未設定為192.168.0.x網段");
            Console.WriteLine("4. 防火牆阻擋端口202");
            Console.WriteLine("5. 網路線未連接或交換機問題");
            Console.WriteLine("\n檢查步驟:");
            Console.WriteLine("- 在RC70上確認Main.prg正在運行");
            Console.WriteLine("- 檢查RC70網路設定是否為192.168.0.100");
            Console.WriteLine("- 檢查PC網路設定是否在192.168.0.x網段");
        }
    }
    
    static async Task TestMultiplePorts()
    {
        Console.WriteLine("掃描RC70常用端口...");
        var ports = new[] { 202, 203, 205, 5000, 8080, 502 };
        
        foreach (var port in ports)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var connectTask = client.ConnectAsync("192.168.0.100", port);
                    var timeoutTask = Task.Delay(3000);
                    
                    var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                    
                    if (completedTask == connectTask && client.Connected)
                    {
                        Console.WriteLine($"✓ 端口 {port} 開放");
                        client.Close();
                    }
                    else
                    {
                        Console.WriteLine($"✗ 端口 {port} 關閉或無回應");
                    }
                }
            }
            catch (Exception)
            {
                Console.WriteLine($"✗ 端口 {port} 拒絕連線");
            }
        }
    }
}