using System;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RobotSimulator
{
    public class CSharpTcpClient
    {
        private const string RC70_IP = "192.168.0.100";
        private const int MAIN_PORT = 202;
        private const int IO_PORT = 203;
        private const int EMG_PORT = 205;
        
        private TcpClient mainClient;
        private NetworkStream mainStream;
        
        public static async Task RunAsync()
        {
            Console.WriteLine("=== C# TCP/IP Client for RC70 ===");
            Console.WriteLine($"Connecting to RC70 at {RC70_IP}:{MAIN_PORT}");
            Console.WriteLine();
            
            var client = new CSharpTcpClient();
            
            if (await client.ConnectAsync())
            {
                await client.RunInteractiveAsync();
            }
            else
            {
                Console.WriteLine("Connection failed. Please check:");
                Console.WriteLine("1. RC70 is powered on and running your modified program");
                Console.WriteLine("2. Network is configured correctly:");
                Console.WriteLine($"   - RC70 IP: {RC70_IP}");
                Console.WriteLine("   - PC IP: 192.168.0.101");
                Console.WriteLine("3. Network cable is connected");
                Console.WriteLine("4. Windows firewall allows the connection");
                Console.WriteLine();
                Console.WriteLine("Run Configure_PC_Network.bat as administrator to set up network");
            }
            
            client.Disconnect();
            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }
        
        public async Task<bool> ConnectAsync()
        {
            try
            {
                Console.WriteLine($"Connecting to {RC70_IP}:{MAIN_PORT}...");
                
                mainClient = new TcpClient();
                await mainClient.ConnectAsync(RC70_IP, MAIN_PORT);
                mainStream = mainClient.GetStream();
                
                Console.WriteLine("✓ Connected to RC70 successfully!");
                
                // Wait for initial response from RC70
                await Task.Delay(1000);
                if (mainStream.DataAvailable)
                {
                    var response = await ReadResponseAsync();
                    Console.WriteLine($"Initial response: {response}");
                }
                
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"✗ Connection failed: {ex.Message}");
                return false;
            }
        }
        
        public async Task RunInteractiveAsync()
        {
            Console.WriteLine();
            Console.WriteLine("=== RC70 Control Interface ===");
            Console.WriteLine("Available commands:");
            Console.WriteLine("  spd,<speed>           - Set speed factor (1-100)");
            Console.WriteLine("  readposition          - Read current robot position");
            Console.WriteLine("  rjoint               - Read joint angles");
            Console.WriteLine("  robotaction,<params>  - Move robot (complex command)");
            Console.WriteLine("  requestio            - Request I/O status");
            Console.WriteLine("  msetout,<state>,<port> - Set output port (1/0, port_number)");
            Console.WriteLine("  getscrew             - Execute screw pickup operation");
            Console.WriteLine("  robotsfree           - Free robot servos");
            Console.WriteLine("  robotslock           - Lock robot servos");
            Console.WriteLine();
            Console.WriteLine("=== AXIS CONTROL COMMANDS ===");
            Console.WriteLine("  movejoint,<joint>,<angle>   - Move joint to absolute angle");
            Console.WriteLine("  jogaxis,<joint>,<increment> - Jog axis by increment");
            Console.WriteLine("  homerobot                   - Home robot to calibration");
            Console.WriteLine("  enablemotor                 - Enable robot motors");
            Console.WriteLine("  disablemotor               - Disable robot motors");
            Console.WriteLine("  quit                       - Exit");
            Console.WriteLine();
            Console.WriteLine("Examples:");
            Console.WriteLine("  spd,50");
            Console.WriteLine("  robotaction,0,0,100,200,50,0,L");
            Console.WriteLine("  msetout,1,4");
            Console.WriteLine("  movejoint,1,45.5     - Move joint 1 to 45.5 degrees");
            Console.WriteLine("  jogaxis,2,5.0        - Jog joint 2 by +5 degrees");
            Console.WriteLine("  homerobot            - Home all axes");
            Console.WriteLine();
            
            while (true)
            {
                Console.Write("RC70> ");
                var input = Console.ReadLine();
                
                if (string.IsNullOrEmpty(input) || input.ToLower() == "quit")
                    break;
                
                if (await SendCommandAsync(input))
                {
                    var response = await ReadResponseAsync();
                    Console.WriteLine($"Response: {response}");
                }
                else
                {
                    Console.WriteLine("Failed to send command. Connection may be lost.");
                    break;
                }
                
                Console.WriteLine();
            }
        }
        
        private async Task<bool> SendCommandAsync(string command)
        {
            try
            {
                // Format command for RC70 (add parameters if needed)
                var formattedCommand = FormatCommand(command);
                
                var data = Encoding.ASCII.GetBytes(formattedCommand + "\r\n");
                await mainStream.WriteAsync(data, 0, data.Length);
                await mainStream.FlushAsync();
                
                Console.WriteLine($"Sent: {formattedCommand}");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Send error: {ex.Message}");
                return false;
            }
        }
        
        private string FormatCommand(string input)
        {
            var parts = input.Split(',');
            var command = parts[0].ToLower();
            
            switch (command)
            {
                case "robotaction":
                    // robotaction command needs 8 parameters
                    // robotaction,moveType,pathType,X,Y,Z,U,handType
                    if (parts.Length < 8)
                    {
                        // Fill missing parameters with defaults
                        var fullCommand = "robotaction,0,0";
                        for (int i = 1; i < parts.Length; i++)
                        {
                            fullCommand += "," + parts[i];
                        }
                        // Add missing parameters
                        for (int i = parts.Length; i < 8; i++)
                        {
                            fullCommand += ",0";
                        }
                        return fullCommand;
                    }
                    break;
                    
                case "getscrew":
                    // getscrew might need position parameters
                    if (parts.Length == 1)
                    {
                        return "getscrew,100,200,5,0"; // Default position
                    }
                    break;
                    
                case "movejoint":
                    // movejoint needs joint number and angle
                    if (parts.Length < 3)
                    {
                        return "movejoint,1,0"; // Default: joint 1 to 0 degrees
                    }
                    break;
                    
                case "jogaxis":
                    // jogaxis needs joint number and increment
                    if (parts.Length < 3)
                    {
                        return "jogaxis,1,5"; // Default: jog joint 1 by 5 degrees
                    }
                    break;
            }
            
            return input;
        }
        
        private async Task<string> ReadResponseAsync()
        {
            try
            {
                var buffer = new byte[1024];
                var bytesRead = await mainStream.ReadAsync(buffer, 0, buffer.Length);
                return Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
            }
            catch (Exception ex)
            {
                return $"Read error: {ex.Message}";
            }
        }
        
        public void Disconnect()
        {
            try
            {
                mainStream?.Close();
                mainClient?.Close();
                Console.WriteLine("Disconnected from RC70");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Disconnect error: {ex.Message}");
            }
        }
        
        // Quick test commands
        public async Task RunQuickTestAsync()
        {
            Console.WriteLine("Running quick test sequence...");
            
            var commands = new[]
            {
                "enablemotor",
                "readposition",
                "rjoint", 
                "spd,50",
                "requestio",
                "movejoint,1,45",
                "movejoint,2,-30", 
                "jogaxis,3,10",
                "homerobot",
                "robotsfree",
                "robotslock"
            };
            
            foreach (var cmd in commands)
            {
                Console.WriteLine($"\nTesting: {cmd}");
                if (await SendCommandAsync(cmd))
                {
                    await Task.Delay(500); // Wait for response
                    var response = await ReadResponseAsync();
                    Console.WriteLine($"Response: {response}");
                }
                await Task.Delay(1000); // Wait between commands
            }
        }
    }
}