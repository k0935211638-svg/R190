using System;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ToroTech.Core.Application;
using ToroTech.Core.Domain;

namespace ToroTech.DevicePack.KeyenceKV
{
    /// <summary>
    /// Real Keyence KV-8000 PLC controller via TCP FX ASCII protocol.
    /// Implements standard IPlcController + brand-specific IKeyenceEmWord.
    ///
    /// IO 讀寫使用 EM 字組 + 位元拆解（與 PLC 程式 EM5000/EM5100 映射一致）。
    /// R 位址格式：word*100 + bit (例: R00102 = word 1, bit 2)
    /// 輸入 R000~R3xx → EM5000+  /  輸出 R3000~R33xx → EM5100+
    /// </summary>
    public class KeyenceKvPlcController : IPlcController, IKeyenceEmWord, IDisposable
    {
        private readonly ILogger<KeyenceKvPlcController> _logger;
        private readonly KeyenceKvOptions _options;
        private TcpClient? _tcpClient;
        private NetworkStream? _networkStream;
        private readonly SemaphoreSlim _sendLock = new(1, 1);
        private bool _isConnected;

        // EM-based IO mapping constants (PLC 程式將 IO 映射到 EM 暫存器)
        private const int EmInputBase = 5000;        // EM5000 = 輸入字組 0 (對應 R000~R015)
        private const int EmOutputBase = 5100;       // EM5100 = 輸出字組 0 (對應 R3000~R3015)
        private const int OutputRelayOffset = 3000;  // 輸出 R 位址起始偏移 (R3000+)

        public string DeviceName => _options.DeviceName;
        public DeviceType DeviceType => _options.DeviceType;
        public bool IsConnected => _isConnected;
        public event EventHandler<DeviceConnectionEventArgs>? ConnectionStateChanged;

        public KeyenceKvPlcController(
            IOptions<KeyenceKvOptions> options,
            ILogger<KeyenceKvPlcController> logger)
        {
            _options = options.Value;
            _logger = logger;
        }

        public async Task<Result<bool>> ConnectAsync(CancellationToken ct = default)
        {
            try
            {
                _logger.LogInformation("Connecting to Keyence PLC {Ip}:{Port}", _options.IpAddress, _options.Port);

                _tcpClient = new TcpClient();
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(_options.ConnectionTimeoutMs);
                await _tcpClient.ConnectAsync(_options.IpAddress, _options.Port, cts.Token);
                _networkStream = _tcpClient.GetStream();

                _isConnected = true;
                _logger.LogInformation("Keyence PLC connected");
                ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(DeviceName, DeviceType, true));
                return Result.Success(true);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Keyence PLC connection failed");
                CleanupConnection();
                return Result.Failure<bool>($"Connection failed: {ex.Message}");
            }
        }

        public async Task DisconnectAsync()
        {
            _logger.LogInformation("Disconnecting Keyence PLC");
            CleanupConnection();
            ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(DeviceName, DeviceType, false));
            await Task.CompletedTask;
        }

        // --- IPlcController (EM 字組 + 位元拆解) ---

        public async Task<Result<bool>> ReadDIAsync(int address, CancellationToken ct = default)
        {
            // R 位址 → EM 字組 + 位元
            // 例: address=102 → word 1, bit 2 → RD EM5001, 取 bit 2
            int wordIndex = address / 100;
            int bitPos = address % 100;

            if (bitPos > 15)
                return Result.Failure<bool>($"Invalid DI address {address}: bit {bitPos} > 15");

            string emAddr = $"EM{EmInputBase + wordIndex}";
            var resp = await SendCommandAsync($"RD {emAddr}\r", ct);
            if (!resp.IsSuccess) return Result.Failure<bool>(resp.Error);

            if (int.TryParse(resp.Value.Trim(), out int wordValue))
            {
                bool bitValue = (wordValue & (1 << bitPos)) != 0;
                return Result.Success(bitValue);
            }

            return Result.Failure<bool>($"Invalid response for {emAddr}");
        }

        public async Task<Result> WriteDOAsync(int address, bool value, CancellationToken ct = default)
        {
            // R3xxx 位址 → EM 字組 + 位元
            // 例: address=3006 → offset=6 → word 0, bit 6 → RMW EM5100 bit 6
            int offset = address - OutputRelayOffset;
            int wordIndex = offset / 100;
            int bitPos = offset % 100;

            if (offset < 0 || bitPos > 15)
                return Result.Failure($"Invalid DO address {address}");

            string emAddr = $"EM{EmOutputBase + wordIndex}";

            // Atomic Read-Modify-Write（持有鎖期間完成讀→改→寫）
            if (_networkStream == null || !_isConnected)
                return Result.Failure("PLC not connected");

            await _sendLock.WaitAsync(ct);
            try
            {
                // 1. Read current word
                var readResp = await SendCommandCoreAsync($"RD {emAddr}\r", ct);
                if (!readResp.IsSuccess) return Result.Failure(readResp.Error);

                if (!int.TryParse(readResp.Value.Trim(), out int currentValue))
                    return Result.Failure($"Invalid response reading {emAddr}");

                // 2. Modify bit
                ushort newValue;
                if (value)
                    newValue = (ushort)(currentValue | (1 << bitPos));
                else
                    newValue = (ushort)(currentValue & ~(1 << bitPos));

                // 3. Write back
                var writeResp = await SendCommandCoreAsync($"WR {emAddr} {newValue}\r", ct);
                if (!writeResp.IsSuccess) return Result.Failure(writeResp.Error);

                _logger.LogDebug("DO RMW {Addr} bit{Bit}={Val}: {Old} -> {New}",
                    emAddr, bitPos, value, currentValue, newValue);
                return Result.Success();
            }
            finally
            {
                _sendLock.Release();
            }
        }

        public async Task<Result<int>> ReadRegisterAsync(int address, CancellationToken ct = default)
        {
            var resp = await SendCommandAsync($"RD DM{address:D5}\r", ct);
            if (!resp.IsSuccess) return Result.Failure<int>(resp.Error);

            if (int.TryParse(resp.Value.Trim(), out int v))
                return Result.Success(v);

            return Result.Failure<int>($"Invalid response for DM{address}");
        }

        public async Task<Result> WriteRegisterAsync(int address, int value, CancellationToken ct = default)
        {
            var resp = await SendCommandAsync($"WR DM{address:D5} {value}\r", ct);
            return resp.IsSuccess ? Result.Success() : Result.Failure(resp.Error);
        }

        public async Task<Result<bool[]>> ReadDIRangeAsync(int startAddress, int count, CancellationToken ct = default)
        {
            // R 位址 → EM 字組批次讀取 + 位元拆解
            int startWordIndex = startAddress / 100;
            int startBitPos = startAddress % 100;

            if (startBitPos > 15)
                return Result.Failure<bool[]>($"Invalid DI start address {startAddress}");

            // 計算需要讀取的 EM 字組數
            int bitsRemaining = count;
            int currentBit = startBitPos;
            int wordsNeeded = 0;
            while (bitsRemaining > 0)
            {
                int bitsInThisWord = Math.Min(16 - currentBit, bitsRemaining);
                wordsNeeded++;
                bitsRemaining -= bitsInThisWord;
                currentBit = 0;
            }

            // 批次讀取 EM 字組
            string emAddr = $"EM{EmInputBase + startWordIndex}";
            var resp = await SendCommandAsync($"RDS {emAddr} {wordsNeeded}\r", ct);
            if (!resp.IsSuccess) return Result.Failure<bool[]>(resp.Error);

            var parts = resp.Value.Trim().Split(' ');
            if (parts.Length < wordsNeeded)
                return Result.Failure<bool[]>($"Expected {wordsNeeded} words from {emAddr}, got {parts.Length}");

            // 解析字組
            ushort[] words = new ushort[wordsNeeded];
            for (int w = 0; w < wordsNeeded; w++)
            {
                if (ushort.TryParse(parts[w], out ushort v))
                    words[w] = v;
            }

            // 拆解位元
            var result = new bool[count];
            int wordIdx = 0;
            int bitIdx = startBitPos;
            for (int i = 0; i < count; i++)
            {
                if (bitIdx >= 16)
                {
                    wordIdx++;
                    bitIdx = 0;
                }
                result[i] = (words[wordIdx] & (1 << bitIdx)) != 0;
                bitIdx++;
            }

            return Result.Success(result);
        }

        public async Task<Result> WriteDORangeAsync(int startAddress, bool[] values, CancellationToken ct = default)
        {
            // R3xxx 位址 → EM 字組批次 Read-Modify-Write
            int offset = startAddress - OutputRelayOffset;
            if (offset < 0)
                return Result.Failure($"Invalid DO range start address {startAddress}");

            int startWordIndex = offset / 100;
            int startBitPos = offset % 100;

            if (startBitPos > 15)
                return Result.Failure($"Invalid DO start address {startAddress}");

            // 計算需要的字組數
            int bitsRemaining = values.Length;
            int currentBit = startBitPos;
            int wordsNeeded = 0;
            while (bitsRemaining > 0)
            {
                int bitsInThisWord = Math.Min(16 - currentBit, bitsRemaining);
                wordsNeeded++;
                bitsRemaining -= bitsInThisWord;
                currentBit = 0;
            }

            string emAddr = $"EM{EmOutputBase + startWordIndex}";

            if (_networkStream == null || !_isConnected)
                return Result.Failure("PLC not connected");

            // Atomic Read-Modify-Write
            await _sendLock.WaitAsync(ct);
            try
            {
                // 1. Read current words
                var readResp = await SendCommandCoreAsync($"RDS {emAddr} {wordsNeeded}\r", ct);
                if (!readResp.IsSuccess) return Result.Failure(readResp.Error);

                var parts = readResp.Value.Trim().Split(' ');
                ushort[] words = new ushort[wordsNeeded];
                for (int w = 0; w < wordsNeeded && w < parts.Length; w++)
                {
                    if (ushort.TryParse(parts[w], out ushort v))
                        words[w] = v;
                }

                // 2. Modify bits
                int wordIdx = 0;
                int bitIdx = startBitPos;
                for (int i = 0; i < values.Length; i++)
                {
                    if (bitIdx >= 16)
                    {
                        wordIdx++;
                        bitIdx = 0;
                    }
                    if (values[i])
                        words[wordIdx] = (ushort)(words[wordIdx] | (1 << bitIdx));
                    else
                        words[wordIdx] = (ushort)(words[wordIdx] & ~(1 << bitIdx));
                    bitIdx++;
                }

                // 3. Write back all words
                var sb = new StringBuilder();
                sb.Append($"WRS {emAddr} {wordsNeeded}");
                foreach (var w in words)
                    sb.Append($" {w}");
                sb.Append('\r');

                var writeResp = await SendCommandCoreAsync(sb.ToString(), ct);
                return writeResp.IsSuccess ? Result.Success() : Result.Failure(writeResp.Error);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        // --- IKeyenceEmWord ---

        public async Task<Result<int>> ReadEmWordAsync(string emAddress, CancellationToken ct = default)
        {
            var resp = await SendCommandAsync($"RD {emAddress}\r", ct);
            if (!resp.IsSuccess) return Result.Failure<int>(resp.Error);

            if (int.TryParse(resp.Value.Trim(), out int v))
                return Result.Success(v);

            return Result.Failure<int>($"Invalid response for {emAddress}");
        }

        public async Task<Result> WriteEmWordAsync(string emAddress, ushort value, CancellationToken ct = default)
        {
            var resp = await SendCommandAsync($"WR {emAddress} {value}\r", ct);
            return resp.IsSuccess ? Result.Success() : Result.Failure(resp.Error);
        }

        // --- Shared Access ---

        /// <summary>
        /// 公開的指令發送方法，供 MotionController 共用 TCP 連線。
        /// command 不含 \r，方法內部會加上。
        /// </summary>
        public async Task<string> SendRawCommandAsync(string command)
        {
            var result = await SendCommandAsync(command + "\r");
            return result.IsSuccess ? result.Value.Trim() : string.Empty;
        }

        // --- Internal ---

        /// <summary>
        /// 發送指令並等待回應（自動取得鎖）。
        /// </summary>
        private async Task<Result<string>> SendCommandAsync(string command, CancellationToken ct = default)
        {
            if (_networkStream == null || !_isConnected)
                return Result.Failure<string>("PLC not connected");

            await _sendLock.WaitAsync(ct);
            try
            {
                return await SendCommandCoreAsync(command, ct);
            }
            finally
            {
                _sendLock.Release();
            }
        }

        /// <summary>
        /// 發送指令核心邏輯（不取鎖，呼叫端須已持有 _sendLock）。
        /// 供 WriteDOAsync 等需要原子性 Read-Modify-Write 的方法使用。
        /// </summary>
        private async Task<Result<string>> SendCommandCoreAsync(string command, CancellationToken ct = default)
        {
            if (_networkStream == null || !_isConnected)
                return Result.Failure<string>("PLC not connected");

            try
            {
                byte[] data = Encoding.ASCII.GetBytes(command);
                await _networkStream.WriteAsync(data, 0, data.Length, ct);

                byte[] buffer = new byte[1024];
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(_options.CommandTimeoutMs);
                int bytesRead = await _networkStream.ReadAsync(buffer, 0, buffer.Length, cts.Token);
                string response = Encoding.ASCII.GetString(buffer, 0, bytesRead);

                _logger.LogTrace("PLC cmd: {Cmd}, resp: {Resp}", command.TrimEnd(), response.Trim());

                if (response.StartsWith("E", StringComparison.Ordinal))
                    return Result.Failure<string>($"PLC error: {response.Trim()}");

                return Result.Success(response);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "SendCommand failed: {Cmd}", command.TrimEnd());
                return Result.Failure<string>($"Command failed: {ex.Message}");
            }
        }

        private void CleanupConnection()
        {
            _isConnected = false;
            _networkStream?.Close();
            _networkStream = null;
            _tcpClient?.Close();
            _tcpClient?.Dispose();
            _tcpClient = null;
        }

        public void Dispose()
        {
            _sendLock.Dispose();
            CleanupConnection();
        }
    }
}
