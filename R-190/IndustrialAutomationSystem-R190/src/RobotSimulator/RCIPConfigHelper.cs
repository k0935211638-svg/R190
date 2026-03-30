using System;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace RobotSimulator
{
    public class RCIPConfigHelper
    {
        public static async Task RunConfigurationWizardAsync()
        {
            Console.WriteLine("=== RC70 IP Configuration Helper ===");
            Console.WriteLine("This wizard will help you configure network settings for RC70 connection");
            Console.WriteLine();

            // Step 1: 檢測當前網路狀況
            await DetectCurrentNetworkAsync();

            // Step 2: RC70 IP設定建議
            var rcIP = GetRCIPRecommendation();
            var pcIP = GetPCIPRecommendation(rcIP);

            Console.WriteLine();
            Console.WriteLine("=== Recommended Configuration ===");
            Console.WriteLine($"RC70 IP: {rcIP}");
            Console.WriteLine($"PC IP: {pcIP}");
            Console.WriteLine($"Subnet: 255.255.255.0");
            Console.WriteLine();

            // Step 3: 詢問是否套用設定
            Console.Write("Apply this configuration? (y/n): ");
            var apply = Console.ReadLine();

            if (apply?.ToLower() == "y")
            {
                await ApplyNetworkConfigurationAsync(pcIP, rcIP);
            }

            // Step 4: 生成設定文件和指令
            GenerateConfigurationFiles(rcIP, pcIP);
        }

        private static async Task DetectCurrentNetworkAsync()
        {
            Console.WriteLine("=== Current Network Status ===");
            
            var interfaces = NetworkInterface.GetAllNetworkInterfaces();
            foreach (var nic in interfaces)
            {
                if (nic.OperationalStatus == OperationalStatus.Up &&
                    nic.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                    (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                     nic.NetworkInterfaceType == NetworkInterfaceType.Wireless80211))
                {
                    Console.WriteLine($"Interface: {nic.Name}");
                    Console.WriteLine($"  Type: {nic.NetworkInterfaceType}");
                    Console.WriteLine($"  Status: {nic.OperationalStatus}");
                    Console.WriteLine($"  Speed: {nic.Speed / 1000000} Mbps");
                    
                    var ipProps = nic.GetIPProperties();
                    var hasIPv4 = false;
                    
                    foreach (var ip in ipProps.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            Console.WriteLine($"  Current IP: {ip.Address}");
                            Console.WriteLine($"  Subnet Mask: {ip.IPv4Mask}");
                            hasIPv4 = true;
                        }
                    }
                    
                    if (!hasIPv4)
                    {
                        Console.WriteLine("  ⚠ No IPv4 address configured");
                    }
                    
                    // 檢查是否為自動IP (APIPA: 169.254.x.x)
                    foreach (var ip in ipProps.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            var ipStr = ip.Address.ToString();
                            if (ipStr.StartsWith("169.254"))
                            {
                                Console.WriteLine("  ⚠ APIPA address detected - no DHCP server found");
                            }
                        }
                    }
                    
                    Console.WriteLine();
                }
            }

            // 測試基本網路連線
            Console.WriteLine("Testing basic connectivity...");
            if (await TestInternetConnectivity())
            {
                Console.WriteLine("✓ Internet connectivity available");
            }
            else
            {
                Console.WriteLine("✗ No internet connectivity (this is OK for direct RC70 connection)");
            }
            Console.WriteLine();
        }

        private static string GetRCIPRecommendation()
        {
            // 基於現有網路介面建議RC70 IP
            var interfaces = NetworkInterface.GetAllNetworkInterfaces();
            
            foreach (var nic in interfaces)
            {
                if (nic.OperationalStatus == OperationalStatus.Up &&
                    nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet)
                {
                    var ipProps = nic.GetIPProperties();
                    foreach (var ip in ipProps.UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            var ipStr = ip.Address.ToString();
                            var parts = ipStr.Split('.');
                            
                            if (parts.Length == 4 && !ipStr.StartsWith("169.254"))
                            {
                                // 建議同一子網路的不同IP
                                return $"{parts[0]}.{parts[1]}.{parts[2]}.100";
                            }
                        }
                    }
                }
            }
            
            // 預設建議 (使用你的192.168.0.x網段)
            return "192.168.0.100";
        }

        private static string GetPCIPRecommendation(string rcIP)
        {
            var parts = rcIP.Split('.');
            if (parts.Length == 4)
            {
                var lastOctet = int.Parse(parts[3]);
                var newLastOctet = lastOctet == 100 ? 101 : 100;
                return $"{parts[0]}.{parts[1]}.{parts[2]}.{newLastOctet}";
            }
            
            return "192.168.0.101";
        }

        private static async Task<bool> TestInternetConnectivity()
        {
            try
            {
                using (var ping = new Ping())
                {
                    var result = await ping.SendPingAsync("8.8.8.8", 3000);
                    return result.Status == IPStatus.Success;
                }
            }
            catch
            {
                return false;
            }
        }

        private static async Task ApplyNetworkConfigurationAsync(string pcIP, string rcIP)
        {
            Console.WriteLine();
            Console.WriteLine("=== Applying Network Configuration ===");
            
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                await ConfigureWindowsNetworkAsync(pcIP);
            }
            else
            {
                Console.WriteLine("Network configuration on this OS requires manual setup.");
                ShowManualConfigurationSteps(pcIP, rcIP);
            }
        }

        private static async Task ConfigureWindowsNetworkAsync(string pcIP)
        {
            Console.WriteLine("Configuring Windows network adapter...");
            
            try
            {
                // 找到適合的乙太網路介面
                var adapterName = GetEthernetAdapterName();
                if (string.IsNullOrEmpty(adapterName))
                {
                    Console.WriteLine("⚠ Could not find Ethernet adapter. Manual configuration required.");
                    return;
                }
                
                Console.WriteLine($"Configuring adapter: {adapterName}");
                
                // 產生netsh指令
                var commands = new[]
                {
                    $"netsh interface ip set address \"{adapterName}\" static {pcIP} 255.255.255.0",
                    $"netsh interface ip delete dns \"{adapterName}\" all",
                    $"netsh interface ip set dns \"{adapterName}\" static 8.8.8.8"
                };

                foreach (var cmd in commands)
                {
                    Console.WriteLine($"Executing: {cmd}");
                    var success = await ExecuteCommandAsAdminAsync(cmd);
                    if (!success)
                    {
                        Console.WriteLine("⚠ Command failed. You may need to run as administrator.");
                    }
                }
                
                Console.WriteLine("✓ Network configuration applied");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Configuration failed: {ex.Message}");
                Console.WriteLine("Please configure network manually or run as administrator.");
            }
        }

        private static string GetEthernetAdapterName()
        {
            var interfaces = NetworkInterface.GetAllNetworkInterfaces();
            foreach (var nic in interfaces)
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Ethernet &&
                    nic.OperationalStatus == OperationalStatus.Up)
                {
                    return nic.Name;
                }
            }
            return "";
        }

        private static async Task<bool> ExecuteCommandAsAdminAsync(string command)
        {
            try
            {
                var processInfo = new ProcessStartInfo()
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c {command}",
                    UseShellExecute = true,
                    Verb = "runas", // 要求管理員權限
                    CreateNoWindow = true
                };

                using (var process = Process.Start(processInfo))
                {
                    await process.WaitForExitAsync();
                    return process.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void ShowManualConfigurationSteps(string pcIP, string rcIP)
        {
            Console.WriteLine();
            Console.WriteLine("=== Manual Configuration Steps ===");
            Console.WriteLine();
            Console.WriteLine("PC Network Configuration:");
            Console.WriteLine("1. Open Network and Sharing Center");
            Console.WriteLine("2. Click 'Change adapter settings'");
            Console.WriteLine("3. Right-click Ethernet adapter -> Properties");
            Console.WriteLine("4. Select 'Internet Protocol Version 4 (TCP/IPv4)' -> Properties");
            Console.WriteLine("5. Select 'Use the following IP address'");
            Console.WriteLine($"6. IP address: {pcIP}");
            Console.WriteLine($"7. Subnet mask: 255.255.255.0");
            Console.WriteLine("8. Leave gateway blank for direct connection");
            Console.WriteLine("9. Click OK to apply");
            Console.WriteLine();
            Console.WriteLine("RC70 Configuration:");
            Console.WriteLine("1. On RC70 teach pendant, go to Setup menu");
            Console.WriteLine("2. Select 'Network' or 'Communication'");
            Console.WriteLine($"3. Set IP address to: {rcIP} (your RC70 should be 192.168.0.100)");
            Console.WriteLine("4. Set subnet mask to: 255.255.255.0");
            Console.WriteLine("5. Save settings and restart RC70");
        }

        private static void GenerateConfigurationFiles(string rcIP, string pcIP)
        {
            Console.WriteLine();
            Console.WriteLine("=== Generating Configuration Files ===");

            // 產生批次檔案用於設定PC網路
            var batchContent = $@"@echo off
echo Configuring PC network for RC70 connection...
echo.
echo Setting PC IP to {pcIP}
netsh interface ip set address ""Ethernet"" static {pcIP} 255.255.255.0
netsh interface ip delete dns ""Ethernet"" all
echo.
echo Configuration applied.
echo RC70 should be set to: {rcIP}
echo.
pause
";

            var batchPath = "/mnt/d/C#/Projects/IndustrialAutomationSystem/Configure_RC70_Network.bat";
            File.WriteAllText(batchPath, batchContent);
            Console.WriteLine($"✓ Batch file created: {batchPath}");

            // 產生防火牆設定檔案
            var firewallContent = $@"@echo off
echo Setting up Windows Firewall for RC70...
echo.
netsh advfirewall firewall add rule name=""RC70 Main Port"" dir=in action=allow protocol=TCP localport=202
netsh advfirewall firewall add rule name=""RC70 IO Port"" dir=in action=allow protocol=TCP localport=203
netsh advfirewall firewall add rule name=""RC70 Emergency Port"" dir=in action=allow protocol=TCP localport=205
netsh advfirewall firewall add rule name=""RC70 Main Port Out"" dir=out action=allow protocol=TCP localport=202
netsh advfirewall firewall add rule name=""RC70 IO Port Out"" dir=out action=allow protocol=TCP localport=203
netsh advfirewall firewall add rule name=""RC70 Emergency Port Out"" dir=out action=allow protocol=TCP localport=205
echo.
echo Firewall rules added for RC70 communication.
pause
";

            var firewallPath = "/mnt/d/C#/Projects/IndustrialAutomationSystem/Setup_RC70_Firewall.bat";
            File.WriteAllText(firewallPath, firewallContent);
            Console.WriteLine($"✓ Firewall setup file created: {firewallPath}");

            // 產生測試腳本
            var testContent = $@"@echo off
echo Testing RC70 network connectivity...
echo.
echo Testing ping to RC70...
ping -n 4 {rcIP}
echo.
echo Testing RC70 ports...
telnet {rcIP} 202
echo.
pause
";

            var testPath = "/mnt/d/C#/Projects/IndustrialAutomationSystem/Test_RC70_Connection.bat";
            File.WriteAllText(testPath, testContent);
            Console.WriteLine($"✓ Connection test file created: {testPath}");

            // 創建網路重設腳本
            var resetContent = $@"@echo off
echo Resetting network to DHCP...
echo.
netsh interface ip set address ""Ethernet"" dhcp
netsh interface ip set dns ""Ethernet"" dhcp
echo.
echo Network reset to automatic configuration.
pause
";

            var resetPath = "/mnt/d/C#/Projects/IndustrialAutomationSystem/Reset_Network_To_DHCP.bat";
            File.WriteAllText(resetPath, resetContent);
            Console.WriteLine($"✓ Network reset file created: {resetPath}");

            RCNetworkDiagnostic.CreateRCConfigurationFile(rcIP, pcIP);
            
            Console.WriteLine();
            Console.WriteLine("=== Next Steps ===");
            Console.WriteLine("1. Run Configure_RC70_Network.bat as administrator to set PC IP");
            Console.WriteLine("2. Run Setup_RC70_Firewall.bat as administrator to configure firewall");
            Console.WriteLine("3. Configure RC70 IP address using teach pendant");
            Console.WriteLine("4. Run Test_RC70_Connection.bat to verify connectivity");
            Console.WriteLine("5. Use Reset_Network_To_DHCP.bat to restore automatic network settings");
        }
    }
}