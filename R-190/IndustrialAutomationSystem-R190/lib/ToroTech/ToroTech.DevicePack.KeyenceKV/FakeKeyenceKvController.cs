using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ToroTech.Core.Application;
using ToroTech.Core.Domain;

namespace ToroTech.DevicePack.KeyenceKV
{
    public class FakeKeyenceKvController : IPlcController, IKeyenceEmWord
    {
        private readonly ILogger<FakeKeyenceKvController> _logger;
        private bool _isConnected;
        private readonly Dictionary<int, bool> _do = new();
        private readonly Dictionary<int, bool> _di = new();
        private readonly Dictionary<int, int> _registers = new();
        private readonly Dictionary<string, int> _emWords = new();

        public string DeviceName => "FakeKeyenceKV";
        public DeviceType DeviceType => DeviceType.PLC;
        public bool IsConnected => _isConnected;
        public event EventHandler<DeviceConnectionEventArgs>? ConnectionStateChanged;

        public FakeKeyenceKvController(ILogger<FakeKeyenceKvController> logger) { _logger = logger; }

        public async Task<Result<bool>> ConnectAsync(CancellationToken ct = default)
        {
            await Task.Delay(50, ct);
            _isConnected = true;
            _logger.LogInformation("[FakeKeyenceKV] Connected");
            ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(DeviceName, DeviceType, true));
            return Result.Success(true);
        }

        public async Task DisconnectAsync()
        {
            await Task.Delay(30);
            _isConnected = false;
            ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(DeviceName, DeviceType, false));
        }

        public Task<Result<bool>> ReadDIAsync(int address, CancellationToken ct = default)
        {
            _di.TryGetValue(address, out var val);
            return Task.FromResult(Result.Success(val));
        }

        public Task<Result> WriteDOAsync(int address, bool value, CancellationToken ct = default)
        {
            _do[address] = value;
            _logger.LogInformation("[FakeKeyenceKV] DO[{Addr}] = {Val}", address, value);
            return Task.FromResult(Result.Success());
        }

        public Task<Result<int>> ReadRegisterAsync(int address, CancellationToken ct = default)
        {
            _registers.TryGetValue(address, out var val);
            return Task.FromResult(Result.Success(val));
        }

        public Task<Result> WriteRegisterAsync(int address, int value, CancellationToken ct = default)
        {
            _registers[address] = value;
            return Task.FromResult(Result.Success());
        }

        public Task<Result<bool[]>> ReadDIRangeAsync(int startAddress, int count, CancellationToken ct = default)
        {
            var result = new bool[count];
            for (int i = 0; i < count; i++)
                _di.TryGetValue(startAddress + i, out result[i]);
            return Task.FromResult(Result.Success(result));
        }

        public Task<Result> WriteDORangeAsync(int startAddress, bool[] values, CancellationToken ct = default)
        {
            for (int i = 0; i < values.Length; i++)
                _do[startAddress + i] = values[i];
            return Task.FromResult(Result.Success());
        }

        // --- IKeyenceEmWord ---

        public Task<Result<int>> ReadEmWordAsync(string emAddress, CancellationToken ct = default)
        {
            _emWords.TryGetValue(emAddress, out var val);
            return Task.FromResult(Result.Success(val));
        }

        public Task<Result> WriteEmWordAsync(string emAddress, ushort value, CancellationToken ct = default)
        {
            _emWords[emAddress] = value;
            _logger.LogInformation("[FakeKeyenceKV] EM[{Addr}] = {Val}", emAddress, value);
            return Task.FromResult(Result.Success());
        }

        // Test helpers
        public void SimulateDI(int address, bool value) => _di[address] = value;
        public void SimulateRegister(int address, int value) => _registers[address] = value;
        public void SimulateEmWord(string emAddress, int value) => _emWords[emAddress] = value;
    }
}
