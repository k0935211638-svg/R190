using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace RobotSimulator
{
    public class EpsonRCSimulator
    {
        private TcpListener mainServer;
        private TcpListener ioServer;
        private TcpListener emgServer;
        private bool isRunning = false;
        private CancellationTokenSource cancellationTokenSource;

        // Robot state variables
        private double currentX = 0, currentY = 0, currentZ = 0, currentU = 0;
        private int speedFactor = 10;
        private bool motorOn = false;
        private bool vacuumOn = false;
        private double safeZ = -1;

        // IO state variables
        private byte inputPort0 = 0;
        private byte inputPort1 = 0;
        private byte outputPort0 = 0;
        private int inputBitA = 0;
        private int outputBitA = 0;

        public EpsonRCSimulator()
        {
            cancellationTokenSource = new CancellationTokenSource();
        }

        public async Task StartAsync()
        {
            try
            {
                // Start main server (port 202 equivalent)
                mainServer = new TcpListener(IPAddress.Any, 8002);
                mainServer.Start();
                Console.WriteLine("Main server started on port 8002");

                // Start IO server (port 203 equivalent)
                ioServer = new TcpListener(IPAddress.Any, 8003);
                ioServer.Start();
                Console.WriteLine("IO server started on port 8003");

                // Start Emergency server (port 205 equivalent)
                emgServer = new TcpListener(IPAddress.Any, 8005);
                emgServer.Start();
                Console.WriteLine("Emergency server started on port 8005");

                isRunning = true;
                InitializeRobot();

                // Start listening tasks
                var mainTask = HandleMainConnectionsAsync();
                var ioTask = HandleIOConnectionsAsync();
                var emgTask = HandleEmergencyConnectionsAsync();

                await Task.WhenAll(mainTask, ioTask, emgTask);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error starting simulator: {ex.Message}");
            }
        }

        public void Stop()
        {
            isRunning = false;
            cancellationTokenSource.Cancel();
            mainServer?.Stop();
            ioServer?.Stop();
            emgServer?.Stop();
            Console.WriteLine("Simulator stopped");
        }

        private void InitializeRobot()
        {
            motorOn = true;
            speedFactor = 10;
            safeZ = -1;
            currentX = 100;
            currentY = 100;
            currentZ = 50;
            currentU = 0;
            Console.WriteLine("Robot initialized - Motor ON, Speed 100%");
        }

        private async Task HandleMainConnectionsAsync()
        {
            while (isRunning)
            {
                try
                {
                    var tcpClient = await mainServer.AcceptTcpClientAsync();
                    Console.WriteLine("Main client connected");
                    _ = Task.Run(() => ProcessMainClientAsync(tcpClient));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Main connection error: {ex.Message}");
                }
            }
        }

        private async Task HandleIOConnectionsAsync()
        {
            while (isRunning)
            {
                try
                {
                    var tcpClient = await ioServer.AcceptTcpClientAsync();
                    Console.WriteLine("IO client connected");
                    _ = Task.Run(() => ProcessIOClientAsync(tcpClient));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"IO connection error: {ex.Message}");
                }
            }
        }

        private async Task HandleEmergencyConnectionsAsync()
        {
            while (isRunning)
            {
                try
                {
                    var tcpClient = await emgServer.AcceptTcpClientAsync();
                    Console.WriteLine("Emergency client connected");
                    _ = Task.Run(() => ProcessEmergencyClientAsync(tcpClient));
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Emergency connection error: {ex.Message}");
                }
            }
        }

        private async Task ProcessMainClientAsync(TcpClient client)
        {
            var stream = client.GetStream();
            var buffer = new byte[1024];

            try
            {
                // Send start message
                await SendResponseAsync(stream, "start");

                while (client.Connected && isRunning)
                {
                    var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0) break;

                    var message = Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
                    await ProcessMainCommandAsync(stream, message);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Main client error: {ex.Message}");
            }
            finally
            {
                client.Close();
                Console.WriteLine("Main client disconnected");
            }
        }

        private async Task ProcessIOClientAsync(TcpClient client)
        {
            var stream = client.GetStream();
            var buffer = new byte[1024];

            try
            {
                while (client.Connected && isRunning)
                {
                    var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0) break;

                    var message = Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
                    await ProcessIOCommandAsync(stream, message);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"IO client error: {ex.Message}");
            }
            finally
            {
                client.Close();
                Console.WriteLine("IO client disconnected");
            }
        }

        private async Task ProcessEmergencyClientAsync(TcpClient client)
        {
            var stream = client.GetStream();
            var buffer = new byte[1024];

            try
            {
                while (client.Connected && isRunning)
                {
                    var bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length);
                    if (bytesRead == 0) break;

                    var message = Encoding.ASCII.GetString(buffer, 0, bytesRead).Trim();
                    await ProcessEmergencyCommandAsync(stream, message);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Emergency client error: {ex.Message}");
            }
            finally
            {
                client.Close();
                Console.WriteLine("Emergency client disconnected");
            }
        }

        private async Task ProcessMainCommandAsync(NetworkStream stream, string message)
        {
            var parts = message.Split(',');
            if (parts.Length == 0) return;

            var cmd = parts[0].Trim();
            Console.WriteLine($"Main command received: {cmd}");

            try
            {
                switch (cmd.ToLower())
                {
                    case "spd":
                        await HandleSpeedCommand(stream, parts);
                        break;
                    case "rp":
                    case "readposition":
                        await HandleReadPositionCommand(stream);
                        break;
                    case "rjoint":
                        await HandleReadJointCommand(stream);
                        break;
                    case "rb":
                    case "robotaction":
                        await HandleRobotActionCommand(stream, parts);
                        break;
                    case "requestio":
                        await HandleRequestIOCommand(stream);
                        break;
                    case "safez":
                        await HandleSafeZCommand(stream, parts);
                        break;
                    case "msetout":
                        await HandleSetOutputCommand(stream, parts);
                        break;
                    case "getscrew":
                        await HandleGetScrewCommand(stream, parts);
                        break;
                    case "robotsfree":
                        await HandleRobotSFreeCommand(stream);
                        break;
                    case "robotslock":
                        await HandleRobotSLockCommand(stream);
                        break;
                    default:
                        await SendResponseAsync(stream, $"{cmd}_err,Unknown command");
                        break;
                }
            }
            catch (Exception ex)
            {
                await SendResponseAsync(stream, $"{cmd}_err,{ex.Message}");
            }
        }

        private async Task ProcessIOCommandAsync(NetworkStream stream, string message)
        {
            var parts = message.Split(',');
            if (parts.Length == 0) return;

            var cmd = parts[0].Trim();
            Console.WriteLine($"IO command received: {cmd}");

            try
            {
                switch (cmd.ToLower())
                {
                    case "requestio":
                        await HandleIORequestCommand(stream);
                        break;
                    case "out":
                        await HandleIOOutputCommand(stream, parts);
                        break;
                    case "abortact":
                        await HandleAbortCommand(stream);
                        break;
                    default:
                        await SendResponseAsync(stream, "Cmd_err");
                        break;
                }
            }
            catch (Exception ex)
            {
                await SendResponseAsync(stream, $"Cmd_err,{ex.Message}");
            }
        }

        private async Task ProcessEmergencyCommandAsync(NetworkStream stream, string message)
        {
            var parts = message.Split(',');
            if (parts.Length == 0) return;

            var cmd = parts[0].Trim();
            Console.WriteLine($"Emergency command received: {cmd}");

            switch (cmd.ToLower())
            {
                case "abortact":
                    await HandleAbortCommand(stream);
                    break;
                default:
                    await SendResponseAsync(stream, "Cmd_err");
                    break;
            }
        }

        #region Command Handlers

        private async Task HandleSpeedCommand(NetworkStream stream, string[] parts)
        {
            if (parts.Length > 1 && int.TryParse(parts[1], out int speed))
            {
                speedFactor = speed == 0 ? 1 : speed;
                Console.WriteLine($"Speed set to: {speedFactor}");
            }
            await SendResponseAsync(stream, "spd_ok");
        }

        private async Task HandleReadPositionCommand(NetworkStream stream)
        {
            var position = $"X:{currentX:F2},Y:{currentY:F2},Z:{currentZ:F2},U:{currentU:F2}";
            await SendResponseAsync(stream, $"readposition_ok,{position}");
        }

        private async Task HandleReadJointCommand(NetworkStream stream)
        {
            var joints = "J1:45.0,J2:30.0,J3:-15.0";
            await SendResponseAsync(stream, $"rjoint_ok,{joints}");
        }

        private async Task HandleRobotActionCommand(NetworkStream stream, string[] parts)
        {
            if (parts.Length >= 6)
            {
                if (double.TryParse(parts[3], out double x) &&
                    double.TryParse(parts[4], out double y) &&
                    double.TryParse(parts[5], out double z))
                {
                    // Simulate robot movement
                    await Task.Delay(100); // Simulate movement time
                    currentX = x;
                    currentY = y;
                    currentZ = z;
                    
                    var position = $"X:{currentX:F2},Y:{currentY:F2},Z:{currentZ:F2},U:{currentU:F2}";
                    Console.WriteLine($"Robot moved to: {position}");
                    await SendResponseAsync(stream, $"robotaction_ok,{position}");
                }
                else
                {
                    await SendResponseAsync(stream, "robotaction_err,Invalid coordinates");
                }
            }
            else
            {
                await SendResponseAsync(stream, "robotaction_err,Insufficient parameters");
            }
        }

        private async Task HandleRequestIOCommand(NetworkStream stream)
        {
            var position = $"X:{currentX:F2},Y:{currentY:F2},Z:{currentZ:F2},U:{currentU:F2}";
            var ioStatus = $"{inputPort0},{inputPort1},{inputBitA},{outputPort0},{outputBitA}#{position}";
            await SendResponseAsync(stream, $"requestio_ok,{ioStatus}");
        }

        private async Task HandleSafeZCommand(NetworkStream stream, string[] parts)
        {
            if (parts.Length > 1 && double.TryParse(parts[1], out double z))
            {
                currentZ = z;
                safeZ = z;
                var position = $"X:{currentX:F2},Y:{currentY:F2},Z:{currentZ:F2},U:{currentU:F2}";
                Console.WriteLine($"Moved to SafeZ: {z}");
                await SendResponseAsync(stream, $"safez_ok,{position}");
            }
            else
            {
                await SendResponseAsync(stream, "safez_err,Invalid Z coordinate");
            }
        }

        private async Task HandleSetOutputCommand(NetworkStream stream, string[] parts)
        {
            if (parts.Length > 2 && 
                int.TryParse(parts[1], out int state) && 
                int.TryParse(parts[2], out int port))
            {
                if (state == 1)
                {
                    outputPort0 |= (byte)(1 << port);
                }
                else
                {
                    outputPort0 &= (byte)~(1 << port);
                }
                Console.WriteLine($"Output port {port} set to {state}");
                await SendResponseAsync(stream, "msetout_ok");
            }
            else
            {
                await SendResponseAsync(stream, "msetout_err,Invalid parameters");
            }
        }

        private async Task HandleGetScrewCommand(NetworkStream stream, string[] parts)
        {
            // Simulate screw pickup operation
            await Task.Delay(200); // Simulate movement and pickup time
            vacuumOn = true;
            Console.WriteLine("Vacuum ON - Screw picked up");
            await SendResponseAsync(stream, "getscrew_ok");
        }

        private async Task HandleRobotSFreeCommand(NetworkStream stream)
        {
            Console.WriteLine("Robot servos freed");
            await SendResponseAsync(stream, "robotsfree_ok");
        }

        private async Task HandleRobotSLockCommand(NetworkStream stream)
        {
            Console.WriteLine("Robot servos locked and initialized");
            InitializeRobot();
            await SendResponseAsync(stream, "robotslock_ok");
        }

        private async Task HandleIORequestCommand(NetworkStream stream)
        {
            var position = $"X:{currentX:F2},Y:{currentY:F2},Z:{currentZ:F2},U:{currentU:F2}";
            var ioStatus = $"{inputPort0},{inputPort1},{inputBitA},{outputPort0},{outputBitA}#{position}";
            await SendResponseAsync(stream, $"requestio_ok,{ioStatus}");
        }

        private async Task HandleIOOutputCommand(NetworkStream stream, string[] parts)
        {
            if (parts.Length > 2 && 
                int.TryParse(parts[1], out int state) && 
                int.TryParse(parts[2], out int port))
            {
                if (state == 1)
                {
                    outputPort0 |= (byte)(1 << port);
                }
                else
                {
                    outputPort0 &= (byte)~(1 << port);
                }
                Console.WriteLine($"IO Output port {port} set to {state}");
                await SendResponseAsync(stream, "out_ok");
            }
            else
            {
                await SendResponseAsync(stream, "out_err,Invalid parameters");
            }
        }

        private async Task HandleAbortCommand(NetworkStream stream)
        {
            Console.WriteLine("Emergency abort activated!");
            await SendResponseAsync(stream, "abortact_ok");
        }

        #endregion

        private async Task SendResponseAsync(NetworkStream stream, string response)
        {
            var responseBytes = Encoding.ASCII.GetBytes(response + "\r\n");
            await stream.WriteAsync(responseBytes, 0, responseBytes.Length);
            await stream.FlushAsync();
            Console.WriteLine($"Response sent: {response}");
        }
    }
}