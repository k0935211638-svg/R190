using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.IO;

namespace RobotSimulator
{
    public class RCNetworkDiagnostic
    {
        private const int RC_PORT_202 = 202;  // RC主控制埠
        private const int RC_PORT_203 = 203;  // RC IO埠
        private const int RC_PORT_205 = 205;  // RC緊急埠

        public static async Task RunDiagnosticAsync()
        {
            Console.WriteLine("=== Epson RC Network Diagnostic Tool ===");
            Console.WriteLine("This tool helps diagnose RC network configuration issues");
            Console.WriteLine();

            // 1. 檢查網路介面
            CheckNetworkInterfaces();
            Console.WriteLine();

            // 2. 檢查常用RC IP範圍
            await CheckCommonRCIPs();
            Console.WriteLine();

            // 3. 掃描RC埠
            Console.Write("Enter RC70 IP address (or press Enter to scan): ");
            var rcIP = Console.ReadLine();
            
            if (string.IsNullOrEmpty(rcIP))
            {
                await ScanForRCDevices();
            }
            else
            {
                await TestRCConnection(rcIP);
            }

            // 4. 生成配置建議
            GenerateConfigurationAdvice();
        }

        private static void CheckNetworkInterfaces()
        {
            Console.WriteLine("=== Network Interfaces Check ===");
            
            var interfaces = NetworkInterface.GetAllNetworkInterfaces();
            foreach (var nic in interfaces)
            {
                if (nic.OperationalStatus == OperationalStatus.Up &&
                    nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    Console.WriteLine($"Interface: {nic.Name}");
                    Console.WriteLine($"  Type: {nic.NetworkInterfaceType}");
                    Console.WriteLine($"  Status: {nic.OperationalStatus}");
                    
                    var ipProps = nic.GetIPProperties();
                    foreach (var ip in ipProps.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            Console.WriteLine($"  IP: {ip.Address}");
                            Console.WriteLine($"  Subnet: {ip.IPv4Mask}");
                        }
                    }
                    Console.WriteLine();
                }
            }
        }

        private static async Task CheckCommonRCIPs()
        {
            Console.WriteLine("=== Checking Common RC70 IP Ranges ===");
            
            string[] commonRanges = {
                "192.168.1",
                "192.168.0", 
                "10.0.0",
                "172.16.0"
            };

            foreach (var range in commonRanges)
            {
                Console.WriteLine($"Scanning range: {range}.x");
                bool found = false;
                
                for (int i = 1; i <= 254; i++)
                {
                    var ip = $"{range}.{i}";
                    if (await PingHost(ip, 100))
                    {
                        Console.WriteLine($"  Found device at: {ip}");
                        if (await TestRCPorts(ip))
                        {
                            Console.WriteLine($"  *** RC70 detected at: {ip} ***");
                        }
                        found = true;
                    }
                }
                
                if (!found)
                {
                    Console.WriteLine($"  No devices found in {range}.x");
                }
                Console.WriteLine();
            }
        }

        private static async Task ScanForRCDevices()
        {
            Console.WriteLine("=== Scanning for RC70 devices ===");
            Console.WriteLine("This may take a few minutes...");
            
            // 取得本機IP範圍
            var localIPs = GetLocalIPRanges();
            
            foreach (var range in localIPs)
            {
                Console.WriteLine($"Scanning local range: {range}");
                await ScanIPRange(range);
            }
        }

        private static string[] GetLocalIPRanges()
        {
            var ranges = new List<string>();
            var interfaces = NetworkInterface.GetAllNetworkInterfaces();
            
            foreach (var nic in interfaces)
            {
                if (nic.OperationalStatus == OperationalStatus.Up &&
                    nic.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    var ipProps = nic.GetIPProperties();
                    foreach (var ip in ipProps.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            var ipStr = ip.Address.ToString();
                            var parts = ipStr.Split('.');
                            if (parts.Length == 4)
                            {
                                var range = $"{parts[0]}.{parts[1]}.{parts[2]}";
                                if (!ranges.Contains(range))
                                {
                                    ranges.Add(range);
                                }
                            }
                        }
                    }
                }
            }
            
            return ranges.ToArray();
        }

        private static async Task ScanIPRange(string range)
        {
            var tasks = new List<Task>();
            
            for (int i = 1; i <= 254; i++)
            {
                var ip = $"{range}.{i}";
                tasks.Add(CheckSingleIP(ip));
            }
            
            await Task.WhenAll(tasks);
        }

        private static async Task CheckSingleIP(string ip)
        {
            if (await PingHost(ip, 500))
            {
                Console.WriteLine($"Device found: {ip}");
                if (await TestRCPorts(ip))
                {
                    Console.WriteLine($"*** RC70 FOUND: {ip} ***");
                }
            }
        }

        private static async Task<bool> PingHost(string hostname, int timeout)
        {
            try
            {
                using (var ping = new Ping())
                {
                    var result = await ping.SendPingAsync(hostname, timeout);
                    return result.Status == IPStatus.Success;
                }
            }
            catch
            {
                return false;
            }
        }

        private static async Task<bool> TestRCPorts(string ip)
        {
            int[] rcPorts = { RC_PORT_202, RC_PORT_203, RC_PORT_205 };
            int openPorts = 0;
            
            foreach (var port in rcPorts)
            {
                if (await TestPort(ip, port, 1000))
                {
                    openPorts++;
                }
            }
            
            return openPorts >= 1; // 至少有一個RC埠開啟
        }

        private static async Task TestRCConnection(string ip)
        {
            Console.WriteLine($"=== Testing RC Connection to {ip} ===");
            
            // 測試ping
            if (await PingHost(ip, 2000))
            {
                Console.WriteLine($"✓ Ping successful to {ip}");
            }
            else
            {
                Console.WriteLine($"✗ Ping failed to {ip}");
                return;
            }
            
            // 測試RC埠
            int[] rcPorts = { RC_PORT_202, RC_PORT_203, RC_PORT_205 };
            foreach (var port in rcPorts)
            {
                if (await TestPort(ip, port, 2000))
                {
                    Console.WriteLine($"✓ Port {port} is open");
                    
                    // 嘗試連接並測試通訊
                    if (await TestRCCommunication(ip, port))
                    {
                        Console.WriteLine($"✓ RC communication successful on port {port}");
                    }
                    else
                    {
                        Console.WriteLine($"⚠ Port {port} open but no RC response");
                    }
                }
                else
                {
                    Console.WriteLine($"✗ Port {port} is closed or filtered");
                }
            }
        }

        private static async Task<bool> TestPort(string hostname, int port, int timeout)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    var connectTask = client.ConnectAsync(hostname, port);
                    var timeoutTask = Task.Delay(timeout);
                    
                    var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                    
                    if (completedTask == connectTask && client.Connected)
                    {
                        return true;
                    }
                    
                    return false;
                }
            }
            catch
            {
                return false;
            }
        }

        private static async Task<bool> TestRCCommunication(string ip, int port)
        {
            try
            {
                using (var client = new TcpClient())
                {
                    await client.ConnectAsync(ip, port);
                    var stream = client.GetStream();
                    
                    // 等待可能的初始回應
                    await Task.Delay(1000);
                    
                    if (stream.DataAvailable)
                    {
                        var buffer = new byte[1024];
                        var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                        var response = Encoding.ASCII.GetString(buffer, 0, bytesRead);
                        Console.WriteLine($"  Initial response: {response.Trim()}");
                        return true;
                    }
                    
                    return false;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void GenerateConfigurationAdvice()
        {
            Console.WriteLine();
            Console.WriteLine("=== RC70 Network Configuration Advice ===");
            Console.WriteLine();
            Console.WriteLine("Common RC70 network issues and solutions:");
            Console.WriteLine();
            Console.WriteLine("1. Error 2906/2909 - Ethernet port not configured:");
            Console.WriteLine("   - Check RC70 network settings in SPEL+ development environment");
            Console.WriteLine("   - Ensure ethernet cable is connected");
            Console.WriteLine("   - Verify IP address configuration matches your network");
            Console.WriteLine();
            Console.WriteLine("2. Default RC70 network settings:");
            Console.WriteLine("   - Default IP: 192.168.0.100 (or check RC70 display)");
            Console.WriteLine("   - Default ports: 202 (main), 203 (IO), 205 (emergency)");
            Console.WriteLine("   - Ensure your PC is on same subnet");
            Console.WriteLine();
            Console.WriteLine("3. To change RC70 IP address:");
            Console.WriteLine("   - Use RC70 teach pendant menu: Setup -> Network");
            Console.WriteLine("   - Or modify through SPEL+ development environment");
            Console.WriteLine("   - Restart RC70 after IP change");
            Console.WriteLine();
            Console.WriteLine("4. Firewall considerations:");
            Console.WriteLine("   - Ensure Windows firewall allows RC70 ports");
            Console.WriteLine("   - Add firewall rules for ports 202, 203, 205");
            Console.WriteLine();
            Console.WriteLine("5. PC Network Configuration:");
            Console.WriteLine("   - Set PC IP to same subnet as RC70");
            Console.WriteLine("   - Example: RC70=192.168.0.100, PC=192.168.1.101");
            Console.WriteLine("   - Subnet mask: 255.255.255.0");
        }

        public static void CreateRCConfigurationFile(string rcIP, string pcIP)
        {
            var configPath = "/mnt/d/C#/Projects/IndustrialAutomationSystem/RC_Network_Config.txt";
            
            var config = $@"# RC70 Network Configuration
# Generated on {DateTime.Now:yyyy-MM-dd HH:mm:ss}

RC70_IP={rcIP}
PC_IP={pcIP}
MAIN_PORT=202
IO_PORT=203
EMG_PORT=205

# Connection Test Commands:
# ping {rcIP}
# telnet {rcIP} 202

# Firewall Rules (run as administrator):
# netsh advfirewall firewall add rule name=""RC70 Main Port"" dir=in action=allow protocol=TCP localport=202
# netsh advfirewall firewall add rule name=""RC70 IO Port"" dir=in action=allow protocol=TCP localport=203
# netsh advfirewall firewall add rule name=""RC70 EMG Port"" dir=in action=allow protocol=TCP localport=205

# PC Network Adapter Configuration:
# IP Address: {pcIP}
# Subnet Mask: 255.255.255.0
# Gateway: (leave blank for direct connection)
";
            
            File.WriteAllText(configPath, config);
            Console.WriteLine($"Configuration file created: {configPath}");
        }
    }
}