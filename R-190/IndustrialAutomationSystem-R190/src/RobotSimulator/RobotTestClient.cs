using System;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace RobotSimulator
{
    public class RobotTestClient
    {
        private TcpClient mainClient;
        private TcpClient ioClient;
        private TcpClient emgClient;
        private NetworkStream mainStream;
        private NetworkStream ioStream;
        private NetworkStream emgStream;

        public async Task<bool> ConnectAsync(string serverIP = "127.0.0.1")
        {
            try
            {
                // Connect to main server
                mainClient = new TcpClient();
                await mainClient.ConnectAsync(serverIP, 8002);
                mainStream = mainClient.GetStream();
                Console.WriteLine("Connected to main server (port 8002)");

                // Connect to IO server
                ioClient = new TcpClient();
                await ioClient.ConnectAsync(serverIP, 8003);
                ioStream = ioClient.GetStream();
                Console.WriteLine("Connected to IO server (port 8003)");

                // Connect to Emergency server
                emgClient = new TcpClient();
                await emgClient.ConnectAsync(serverIP, 8005);
                emgStream = emgClient.GetStream();
                Console.WriteLine("Connected to Emergency server (port 8005)");

                // Read initial response
                var response = await ReadResponseAsync(mainStream);
                Console.WriteLine($"Initial response: {response}");

                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Connection failed: {ex.Message}");
                return false;
            }
        }

        public async Task RunTestSequenceAsync()
        {
            Console.WriteLine("\n=== Starting Robot Test Sequence ===\n");

            // Test 1: Speed control
            Console.WriteLine("Test 1: Speed Control");
            await SendMainCommandAsync("spd,50");

            // Test 2: Read position
            Console.WriteLine("\nTest 2: Read Position");
            await SendMainCommandAsync("readposition");

            // Test 3: Read joints
            Console.WriteLine("\nTest 3: Read Joints");
            await SendMainCommandAsync("rjoint");

            // Test 4: Robot movement
            Console.WriteLine("\nTest 4: Robot Movement");
            await SendMainCommandAsync("robotaction,0,0,150.5,200.3,-10.2,0,L");

            // Test 5: Request IO status
            Console.WriteLine("\nTest 5: Request IO Status");
            await SendMainCommandAsync("requestio");

            // Test 6: IO operations
            Console.WriteLine("\nTest 6: IO Operations");
            await SendIOCommandAsync("out,1,4"); // Turn on output port 4
            await SendIOCommandAsync("requestio");
            await SendIOCommandAsync("out,0,4"); // Turn off output port 4

            // Test 7: Set output via main
            Console.WriteLine("\nTest 7: Set Output via Main");
            await SendMainCommandAsync("msetout,1,2");

            // Test 8: Safe Z movement
            Console.WriteLine("\nTest 8: Safe Z Movement");
            await SendMainCommandAsync("safez,50.0");

            // Test 9: Get screw operation
            Console.WriteLine("\nTest 9: Get Screw Operation");
            await SendMainCommandAsync("getscrew,100,200,5.0,0");

            // Test 10: Robot servo control
            Console.WriteLine("\nTest 10: Robot Servo Control");
            await SendMainCommandAsync("robotsfree");
            await Task.Delay(1000);
            await SendMainCommandAsync("robotslock");

            // Test 11: Emergency abort
            Console.WriteLine("\nTest 11: Emergency Abort");
            await SendEmergencyCommandAsync("abortact");

            Console.WriteLine("\n=== Test Sequence Completed ===");
        }

        private async Task SendMainCommandAsync(string command)
        {
            try
            {
                var commandBytes = Encoding.ASCII.GetBytes(command + "\r\n");
                await mainStream.WriteAsync(commandBytes, 0, commandBytes.Length);
                await mainStream.FlushAsync();
                Console.WriteLine($"Sent: {command}");

                var response = await ReadResponseAsync(mainStream);
                Console.WriteLine($"Response: {response}");
                await Task.Delay(100); // Small delay between commands
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending main command: {ex.Message}");
            }
        }

        private async Task SendIOCommandAsync(string command)
        {
            try
            {
                var commandBytes = Encoding.ASCII.GetBytes(command + "\r\n");
                await ioStream.WriteAsync(commandBytes, 0, commandBytes.Length);
                await ioStream.FlushAsync();
                Console.WriteLine($"IO Sent: {command}");

                var response = await ReadResponseAsync(ioStream);
                Console.WriteLine($"IO Response: {response}");
                await Task.Delay(100);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending IO command: {ex.Message}");
            }
        }

        private async Task SendEmergencyCommandAsync(string command)
        {
            try
            {
                var commandBytes = Encoding.ASCII.GetBytes(command + "\r\n");
                await emgStream.WriteAsync(commandBytes, 0, commandBytes.Length);
                await emgStream.FlushAsync();
                Console.WriteLine($"EMG Sent: {command}");

                var response = await ReadResponseAsync(emgStream);
                Console.WriteLine($"EMG Response: {response}");
                await Task.Delay(100);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error sending emergency command: {ex.Message}");
            }
        }

        private async Task<string> ReadResponseAsync(NetworkStream stream)
        {
            try
            {
                var buffer = new byte[1024];
                var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                return Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
            }
            catch (Exception ex)
            {
                return $"Error reading response: {ex.Message}";
            }
        }

        public void Disconnect()
        {
            mainStream?.Close();
            ioStream?.Close();
            emgStream?.Close();
            mainClient?.Close();
            ioClient?.Close();
            emgClient?.Close();
            Console.WriteLine("Disconnected from all servers");
        }

        public async Task RunInteractiveTestAsync()
        {
            Console.WriteLine("\n=== Interactive Test Mode ===");
            Console.WriteLine("Available commands:");
            Console.WriteLine("- spd,<speed>: Set speed factor");
            Console.WriteLine("- readposition: Read current position");
            Console.WriteLine("- rjoint: Read joint angles");
            Console.WriteLine("- robotaction,<params>: Move robot");
            Console.WriteLine("- requestio: Request IO status");
            Console.WriteLine("- msetout,<state>,<port>: Set output port");
            Console.WriteLine("- getscrew: Pick up screw");
            Console.WriteLine("- robotsfree: Free robot servos");
            Console.WriteLine("- robotslock: Lock robot servos");
            Console.WriteLine("- io:<command>: Send IO command");
            Console.WriteLine("- emg:<command>: Send emergency command");
            Console.WriteLine("- quit: Exit interactive mode");
            Console.WriteLine();

            while (true)
            {
                Console.Write("Enter command: ");
                var input = Console.ReadLine();
                
                if (string.IsNullOrEmpty(input) || input.ToLower() == "quit")
                    break;

                if (input.StartsWith("io:"))
                {
                    await SendIOCommandAsync(input.Substring(3));
                }
                else if (input.StartsWith("emg:"))
                {
                    await SendEmergencyCommandAsync(input.Substring(4));
                }
                else
                {
                    await SendMainCommandAsync(input);
                }

                Console.WriteLine();
            }
        }
    }
}