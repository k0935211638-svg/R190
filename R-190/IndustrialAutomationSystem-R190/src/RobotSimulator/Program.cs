using System;
using System.Threading;
using System.Threading.Tasks;

namespace RobotSimulator
{
    class Program
    {
        private static EpsonRCSimulator simulator;
        private static RobotTestClient testClient;

        static async Task Main(string[] args)
        {
            Console.WriteLine("=== Epson RC Robot Simulator ===");
            Console.WriteLine("This simulator mimics your RC robot control system");
            Console.WriteLine();

            Console.WriteLine("Select mode:");
            Console.WriteLine("1. Start Simulator Server");
            Console.WriteLine("2. Start Test Client");
            Console.WriteLine("3. Start Both (Simulator + Auto Test)");
            Console.WriteLine("4. Start Both (Simulator + Interactive Test)");
            Console.WriteLine("5. RC70 Network Diagnostic Tool");
            Console.WriteLine("6. RC70 IP Configuration Helper");
            Console.WriteLine("7. C# TCP Client (Connect to Real RC70)");
            Console.Write("Enter choice (1-7): ");

            var choice = Console.ReadLine();

            switch (choice)
            {
                case "1":
                    await StartSimulatorAsync();
                    break;
                case "2":
                    await StartTestClientAsync();
                    break;
                case "3":
                    await StartBothAutoTestAsync();
                    break;
                case "4":
                    await StartBothInteractiveAsync();
                    break;
                case "5":
                    await RCNetworkDiagnostic.RunDiagnosticAsync();
                    break;
                case "6":
                    await RCIPConfigHelper.RunConfigurationWizardAsync();
                    break;
                case "7":
                    await CSharpTcpClient.RunAsync();
                    break;
                default:
                    Console.WriteLine("Invalid choice. Starting simulator server...");
                    await StartSimulatorAsync();
                    break;
            }
        }

        private static async Task StartSimulatorAsync()
        {
            simulator = new EpsonRCSimulator();
            
            Console.WriteLine("Starting Epson RC Simulator...");
            Console.WriteLine("Press 'q' to quit");
            
            var simulatorTask = simulator.StartAsync();
            
            // Monitor for quit command
            var quitTask = Task.Run(() =>
            {
                while (true)
                {
                    var key = Console.ReadKey(true);
                    if (key.KeyChar == 'q' || key.KeyChar == 'Q')
                    {
                        Console.WriteLine("Shutting down simulator...");
                        simulator.Stop();
                        break;
                    }
                }
            });

            await Task.WhenAny(simulatorTask, quitTask);
        }

        private static async Task StartTestClientAsync()
        {
            testClient = new RobotTestClient();
            
            Console.WriteLine("Starting Test Client...");
            Console.Write("Enter server IP (default: 127.0.0.1): ");
            var serverIP = Console.ReadLine();
            if (string.IsNullOrEmpty(serverIP))
                serverIP = "127.0.0.1";

            if (await testClient.ConnectAsync(serverIP))
            {
                Console.WriteLine("Choose test mode:");
                Console.WriteLine("1. Auto Test Sequence");
                Console.WriteLine("2. Interactive Test");
                Console.Write("Enter choice (1-2): ");

                var testChoice = Console.ReadLine();
                if (testChoice == "2")
                {
                    await testClient.RunInteractiveTestAsync();
                }
                else
                {
                    await testClient.RunTestSequenceAsync();
                }

                testClient.Disconnect();
            }
            else
            {
                Console.WriteLine("Failed to connect to simulator. Make sure the simulator is running.");
            }

            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }

        private static async Task StartBothAutoTestAsync()
        {
            // Start simulator
            simulator = new EpsonRCSimulator();
            var simulatorTask = simulator.StartAsync();
            
            Console.WriteLine("Starting simulator and waiting for initialization...");
            await Task.Delay(2000); // Give simulator time to start

            // Start test client
            testClient = new RobotTestClient();
            
            if (await testClient.ConnectAsync("127.0.0.1"))
            {
                await testClient.RunTestSequenceAsync();
                testClient.Disconnect();
            }
            else
            {
                Console.WriteLine("Failed to connect to simulator");
            }

            Console.WriteLine("\nPress any key to stop simulator...");
            Console.ReadKey();
            simulator.Stop();
        }

        private static async Task StartBothInteractiveAsync()
        {
            // Start simulator
            simulator = new EpsonRCSimulator();
            var simulatorTask = simulator.StartAsync();
            
            Console.WriteLine("Starting simulator and waiting for initialization...");
            await Task.Delay(2000); // Give simulator time to start

            // Start test client in interactive mode
            testClient = new RobotTestClient();
            
            if (await testClient.ConnectAsync("127.0.0.1"))
            {
                await testClient.RunInteractiveTestAsync();
                testClient.Disconnect();
            }
            else
            {
                Console.WriteLine("Failed to connect to simulator");
            }

            Console.WriteLine("\nPress any key to stop simulator...");
            Console.ReadKey();
            simulator.Stop();
        }
    }
}