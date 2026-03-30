using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace ToroTech.DevicePack.KeyenceMotion;

/// <summary>
/// PLC 統一輪詢服務 - 批量讀取所有 PLC 狀態
/// 包含: N軸狀態/位置、IO輸入/輸出
/// </summary>
public class PlcPollingService : IPlcPollingService, IDisposable
{
    private readonly ILogger<PlcPollingService> _logger;
    private readonly Func<string, Task<string>> _sendCommandAsync;
    private readonly Func<bool> _isConnected;
    private readonly KeyenceMotionOptions _options;

    private CancellationTokenSource? _pollingCts;
    private Task? _pollingTask;
    private readonly object _stateLock = new();

    // ============ 輪詢設定 ============
    public int PollingIntervalMs { get; set; } = 50;
    public bool IsPolling => _pollingTask != null && !_pollingTask.IsCompleted;

    // ============ 軸狀態快取 ============
    private double[] _axisPositions;
    private bool[] _axisBusy;
    private bool[] _axisDone;
    private bool[] _axisMoving;
    private ushort[] _axisStatusWord;

    // ============ IO 狀態快取 ============
    private ushort _inputWord0;
    private ushort _inputWord1;
    private ushort _inputWord2;
    private ushort _inputWord3;
    private ushort _outputWord0;
    private ushort _outputWord1;
    private ushort _outputWord2;
    private ushort _outputWord3;

    // ============ 時間戳 ============
    public DateTime LastUpdateTime { get; private set; } = DateTime.MinValue;
    public long UpdateCount { get; private set; } = 0;

    // ============ 事件 ============
    public event Action? OnStatusUpdated;
    public event Action<int>? OnAxisMoveComplete;
    public event Action<int, bool>? OnInputChanged;
    public event Action<int, bool>? OnOutputChanged;

    // ============ 上一次狀態 (用於偵測變化) ============
    private bool[] _prevAxisDone;
    private ushort _prevInputWord0;
    private ushort _prevInputWord1;
    private ushort _prevInputWord2;
    private ushort _prevInputWord3;
    private ushort _prevOutputWord0;
    private ushort _prevOutputWord1;
    private ushort _prevOutputWord2;
    private ushort _prevOutputWord3;

    public PlcPollingService(
        ILogger<PlcPollingService> logger,
        Func<string, Task<string>> sendCommandAsync,
        Func<bool> isConnected,
        KeyenceMotionOptions options)
    {
        _logger = logger;
        _sendCommandAsync = sendCommandAsync;
        _isConnected = isConnected;
        _options = options;

        PollingIntervalMs = options.PollingIntervalMs;

        // 初始化陣列
        int axisCount = options.AxisCount;
        _axisPositions = new double[axisCount];
        _axisBusy = new bool[axisCount];
        _axisDone = new bool[axisCount];
        _axisMoving = new bool[axisCount];
        _axisStatusWord = new ushort[axisCount];
        _prevAxisDone = new bool[axisCount];
    }

    #region 公開屬性 - 軸狀態

    public double GetAxisPosition(int axisNumber)
    {
        if (axisNumber < 1 || axisNumber > _options.AxisCount) return 0;
        lock (_stateLock) { return _axisPositions[axisNumber - 1]; }
    }

    public bool GetAxisBusy(int axisNumber)
    {
        if (axisNumber < 1 || axisNumber > _options.AxisCount) return false;
        lock (_stateLock) { return _axisBusy[axisNumber - 1]; }
    }

    public bool GetAxisDone(int axisNumber)
    {
        if (axisNumber < 1 || axisNumber > _options.AxisCount) return false;
        lock (_stateLock) { return _axisDone[axisNumber - 1]; }
    }

    public bool GetAxisMoving(int axisNumber)
    {
        if (axisNumber < 1 || axisNumber > _options.AxisCount) return false;
        lock (_stateLock) { return _axisMoving[axisNumber - 1]; }
    }

    public ushort GetAxisStatusWord(int axisNumber)
    {
        if (axisNumber < 1 || axisNumber > _options.AxisCount) return 0;
        lock (_stateLock) { return _axisStatusWord[axisNumber - 1]; }
    }

    public bool IsAxisAtPosition(int axisNumber, double targetPosition, double tolerance = 0.5)
    {
        double currentPos = GetAxisPosition(axisNumber);
        return Math.Abs(currentPos - targetPosition) <= tolerance;
    }

    public bool IsAxisMoveComplete(int axisNumber, double targetPosition, double tolerance = 0.5)
    {
        lock (_stateLock)
        {
            if (axisNumber < 1 || axisNumber > _options.AxisCount) return false;
            int idx = axisNumber - 1;

            bool done = _axisDone[idx];
            bool positionReached = Math.Abs(_axisPositions[idx] - targetPosition) <= tolerance;
            bool notMoving = !_axisMoving[idx] && !_axisBusy[idx];

            return done || (positionReached && notMoving);
        }
    }

    #endregion

    #region 公開屬性 - IO 狀態

    public bool GetInput(int inputNumber)
    {
        if (inputNumber < 1 || inputNumber > 64) return false;
        lock (_stateLock)
        {
            if (inputNumber <= 16)
                return (_inputWord0 & (1 << (inputNumber - 1))) != 0;
            else if (inputNumber <= 32)
                return (_inputWord1 & (1 << (inputNumber - 17))) != 0;
            else if (inputNumber <= 48)
                return (_inputWord2 & (1 << (inputNumber - 33))) != 0;
            else
                return (_inputWord3 & (1 << (inputNumber - 49))) != 0;
        }
    }

    public bool GetOutput(int outputNumber)
    {
        if (outputNumber < 1 || outputNumber > 64) return false;
        lock (_stateLock)
        {
            if (outputNumber <= 16)
                return (_outputWord0 & (1 << (outputNumber - 1))) != 0;
            else if (outputNumber <= 32)
                return (_outputWord1 & (1 << (outputNumber - 17))) != 0;
            else if (outputNumber <= 48)
                return (_outputWord2 & (1 << (outputNumber - 33))) != 0;
            else
                return (_outputWord3 & (1 << (outputNumber - 49))) != 0;
        }
    }

    public (ushort Word0, ushort Word1, ushort Word2, ushort Word3) GetInputWords()
    {
        lock (_stateLock) { return (_inputWord0, _inputWord1, _inputWord2, _inputWord3); }
    }

    public (ushort Word0, ushort Word1, ushort Word2, ushort Word3) GetOutputWords()
    {
        lock (_stateLock) { return (_outputWord0, _outputWord1, _outputWord2, _outputWord3); }
    }

    #endregion

    #region 輪詢控制

    public void StartPolling()
    {
        if (IsPolling)
        {
            _logger.LogWarning("輪詢已在執行中");
            return;
        }

        _pollingCts = new CancellationTokenSource();
        _pollingTask = Task.Run(async () => await PollingLoopAsync(_pollingCts.Token));
        _logger.LogInformation("PLC 統一輪詢已啟動 (間隔: {Interval}ms, 軸數: {AxisCount})",
            PollingIntervalMs, _options.AxisCount);
    }

    public void StopPolling()
    {
        if (!IsPolling) return;

        _pollingCts?.Cancel();
        // 不阻塞等待（避免 UI 凍結），僅取消並清理參照
        _pollingCts?.Dispose();
        _pollingCts = null;
        _pollingTask = null;

        _logger.LogInformation("PLC 統一輪詢已停止");
    }

    public async Task StopPollingAsync()
    {
        if (!IsPolling) return;

        _pollingCts?.Cancel();
        if (_pollingTask != null && !_pollingTask.IsCompleted)
        {
            try
            {
                await Task.WhenAny(_pollingTask, Task.Delay(3000));
            }
            catch { /* Cancel / Dispose 例外，正常 */ }
        }

        _pollingCts?.Dispose();
        _pollingCts = null;
        _pollingTask = null;

        _logger.LogInformation("PLC 統一輪詢已停止");
    }

    public bool IsPaused { get; set; } = false;

    public async Task ExecuteWithPausedPollingAsync(Func<Task> action)
    {
        bool wasPolling = IsPolling && !IsPaused;
        if (wasPolling)
        {
            IsPaused = true;
            await Task.Delay(10);
        }

        try
        {
            await action();
        }
        finally
        {
            if (wasPolling)
            {
                IsPaused = false;
            }
        }
    }

    #endregion

    #region 輪詢核心

    private async Task PollingLoopAsync(CancellationToken token)
    {
        int errorBackoffMs = PollingIntervalMs;

        while (!token.IsCancellationRequested)
        {
            try
            {
                if (!IsPaused && _isConnected())
                {
                    await ReadAllStatusAsync();
                }

                errorBackoffMs = PollingIntervalMs; // 成功時重置退避
                await Task.Delay(PollingIntervalMs, token);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "輪詢讀取錯誤，退避 {Ms}ms", errorBackoffMs);
                try { await Task.Delay(errorBackoffMs, token); }
                catch (OperationCanceledException) { break; }
                errorBackoffMs = Math.Min(errorBackoffMs * 2, 5000); // 指數退避，上限 5 秒
            }
        }
    }

    private async Task ReadAllStatusAsync()
    {
        await ReadIoStatusAsync();
        await ReadAxisMcStatusAsync();
        await ReadAxisStatusAsync();

        LastUpdateTime = DateTime.Now;
        UpdateCount++;

        OnStatusUpdated?.Invoke();
        CheckAxisCompleteEvents();
        CheckInputChangeEvents();
        CheckOutputChangeEvents();
    }

    private async Task ReadIoStatusAsync()
    {
        try
        {
            var mc = _options.McAddresses;

            string inResult = await _sendCommandAsync($"RDS EM{mc.IoInputBase} 4");
            if (!string.IsNullOrEmpty(inResult))
            {
                var values = inResult.Trim().Split(' ');
                lock (_stateLock)
                {
                    if (values.Length >= 1 && ushort.TryParse(values[0], out ushort v0))
                        _inputWord0 = v0;
                    if (values.Length >= 2 && ushort.TryParse(values[1], out ushort v1))
                        _inputWord1 = v1;
                    if (values.Length >= 3 && ushort.TryParse(values[2], out ushort v2))
                        _inputWord2 = v2;
                    if (values.Length >= 4 && ushort.TryParse(values[3], out ushort v3))
                        _inputWord3 = v3;
                }
            }

            string outResult = await _sendCommandAsync($"RDS EM{mc.IoOutputBase} 4");
            if (!string.IsNullOrEmpty(outResult))
            {
                var values = outResult.Trim().Split(' ');
                lock (_stateLock)
                {
                    if (values.Length >= 1 && ushort.TryParse(values[0], out ushort v0))
                        _outputWord0 = v0;
                    if (values.Length >= 2 && ushort.TryParse(values[1], out ushort v1))
                        _outputWord1 = v1;
                    if (values.Length >= 3 && ushort.TryParse(values[2], out ushort v2))
                        _outputWord2 = v2;
                    if (values.Length >= 4 && ushort.TryParse(values[3], out ushort v3))
                        _outputWord3 = v3;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "讀取 IO 狀態失敗");
        }
    }

    private async Task ReadAxisMcStatusAsync()
    {
        try
        {
            var mc = _options.McAddresses;

            for (int axis = 1; axis <= _options.AxisCount; axis++)
            {
                int baseAddr = mc.McMoveAbsoluteBase + (axis - 1) * mc.McMoveAbsoluteAxisOffset;
                string statusResult = await _sendCommandAsync($"RDS EM{baseAddr + 12} 1");
                if (!string.IsNullOrEmpty(statusResult))
                {
                    if (ushort.TryParse(statusResult.Trim(), out ushort statusWord))
                    {
                        lock (_stateLock)
                        {
                            _axisDone[axis - 1] = (statusWord & 0x02) != 0;
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "讀取軸 MC 狀態失敗");
        }
    }

    private async Task ReadAxisStatusAsync()
    {
        try
        {
            var mc = _options.McAddresses;

            for (int axis = 1; axis <= _options.AxisCount; axis++)
            {
                int baseAddr = mc.McGetStatusBase + (axis - 1) * mc.McGetStatusAxisOffset;

                // 批次讀取：EM{baseAddr+4} 起共 14 個 word，涵蓋 status(+4) 和 position(+16,+17)
                string batchResult = await _sendCommandAsync($"RDS EM{baseAddr + 4} 14");
                if (!string.IsNullOrEmpty(batchResult))
                {
                    var values = batchResult.Trim().Split(' ');

                    // values[0] = offset+4 (狀態字)
                    if (values.Length >= 1 && ushort.TryParse(values[0], out ushort statusWord))
                    {
                        lock (_stateLock)
                        {
                            _axisStatusWord[axis - 1] = statusWord;
                            _axisBusy[axis - 1] = (statusWord & 0x0008) != 0;
                        }
                    }

                    // values[12] = offset+16 (位置 low), values[13] = offset+17 (位置 high)
                    if (values.Length >= 14 &&
                        int.TryParse(values[12], out int lowWord) &&
                        int.TryParse(values[13], out int highWord))
                    {
                        int position = (highWord << 16) | (lowWord & 0xFFFF);
                        if ((highWord & 0x8000) != 0)
                        {
                            position |= unchecked((int)0xFFFF0000);
                        }

                        double positionMm = position / _options.PulsePerMm;

                        lock (_stateLock)
                        {
                            double prevPos = _axisPositions[axis - 1];
                            _axisMoving[axis - 1] = Math.Abs(positionMm - prevPos) > 0.01;
                            _axisPositions[axis - 1] = positionMm;
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "讀取軸狀態失敗");
        }
    }

    private void CheckAxisCompleteEvents()
    {
        // 收集變更（lock 內），觸發事件（lock 外）— 避免死鎖
        var completedAxes = new List<int>();
        lock (_stateLock)
        {
            for (int i = 0; i < _options.AxisCount; i++)
            {
                if (_axisDone[i] && !_prevAxisDone[i])
                {
                    completedAxes.Add(i + 1);
                }
                _prevAxisDone[i] = _axisDone[i];
            }
        }
        foreach (var axis in completedAxes)
            OnAxisMoveComplete?.Invoke(axis);
    }

    private void CheckInputChangeEvents()
    {
        // 收集變更（lock 內），觸發事件（lock 外）— 避免死鎖
        var changes = new List<(int bit, bool value, string label)>();
        lock (_stateLock)
        {
            if (_inputWord0 != _prevInputWord0)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevInputWord0 & (1 << bit)) != 0;
                    bool curr = (_inputWord0 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 1, curr, $"R0{bit:D2}"));
                }
                _prevInputWord0 = _inputWord0;
            }

            if (_inputWord1 != _prevInputWord1)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevInputWord1 & (1 << bit)) != 0;
                    bool curr = (_inputWord1 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 17, curr, $"R1{bit:D2}"));
                }
                _prevInputWord1 = _inputWord1;
            }

            if (_inputWord2 != _prevInputWord2)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevInputWord2 & (1 << bit)) != 0;
                    bool curr = (_inputWord2 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 33, curr, $"R2{bit:D2}"));
                }
                _prevInputWord2 = _inputWord2;
            }

            if (_inputWord3 != _prevInputWord3)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevInputWord3 & (1 << bit)) != 0;
                    bool curr = (_inputWord3 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 49, curr, $"R3{bit:D2}"));
                }
                _prevInputWord3 = _inputWord3;
            }
        }
        // lock 外安全觸發事件
        foreach (var (bit, value, label) in changes)
        {
            _logger.LogInformation("[IO] {Label} {State}", label, value ? "ON" : "OFF");
            OnInputChanged?.Invoke(bit, value);
        }
    }

    private void CheckOutputChangeEvents()
    {
        // 收集變更（lock 內），觸發事件（lock 外）— 避免死鎖
        var changes = new List<(int bit, bool value, string label)>();
        lock (_stateLock)
        {
            if (_outputWord0 != _prevOutputWord0)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevOutputWord0 & (1 << bit)) != 0;
                    bool curr = (_outputWord0 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 1, curr, $"R30{bit:D2}"));
                }
                _prevOutputWord0 = _outputWord0;
            }

            if (_outputWord1 != _prevOutputWord1)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevOutputWord1 & (1 << bit)) != 0;
                    bool curr = (_outputWord1 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 17, curr, $"R31{bit:D2}"));
                }
                _prevOutputWord1 = _outputWord1;
            }

            if (_outputWord2 != _prevOutputWord2)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevOutputWord2 & (1 << bit)) != 0;
                    bool curr = (_outputWord2 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 33, curr, $"R32{bit:D2}"));
                }
                _prevOutputWord2 = _outputWord2;
            }

            if (_outputWord3 != _prevOutputWord3)
            {
                for (int bit = 0; bit < 16; bit++)
                {
                    bool prev = (_prevOutputWord3 & (1 << bit)) != 0;
                    bool curr = (_outputWord3 & (1 << bit)) != 0;
                    if (prev != curr)
                        changes.Add((bit + 49, curr, $"R33{bit:D2}"));
                }
                _prevOutputWord3 = _outputWord3;
            }
        }
        // lock 外安全觸發事件
        foreach (var (bit, value, label) in changes)
        {
            _logger.LogInformation("[IO] {Label} {State}", label, value ? "ON" : "OFF");
            OnOutputChanged?.Invoke(bit, value);
        }
    }

    #endregion

    #region 等待方法

    public async Task<bool> WaitAxisMoveCompleteAsync(
        int axisNumber,
        double targetPosition,
        int timeoutMs = 30000,
        double tolerance = 0.5,
        CancellationToken ct = default)
    {
        if (axisNumber < 1 || axisNumber > _options.AxisCount) return false;

        var startTime = DateTime.Now;
        int stableCount = 0;
        const int requiredStableCount = 3;

        _logger.LogDebug("軸{Axis} 等待移動完成 - 目標: {Target:F2}mm", axisNumber, targetPosition);

        while (!ct.IsCancellationRequested)
        {
            bool complete = IsAxisMoveComplete(axisNumber, targetPosition, tolerance);

            if (complete)
            {
                stableCount++;
                if (stableCount >= requiredStableCount)
                {
                    double pos = GetAxisPosition(axisNumber);
                    _logger.LogInformation("軸{Axis} 移動完成 - 位置: {Pos:F2}mm", axisNumber, pos);
                    return true;
                }
            }
            else
            {
                stableCount = 0;
            }

            if ((DateTime.Now - startTime).TotalMilliseconds >= timeoutMs)
            {
                double currentPos = GetAxisPosition(axisNumber);
                _logger.LogDebug("軸{Axis} 等待中 - 位置: {Pos:F2}mm, 目標: {Target:F2}mm",
                    axisNumber, currentPos, targetPosition);
                return false;
            }

            await Task.Delay(PollingIntervalMs, ct);
        }

        return false;
    }

    public async Task<bool> WaitMultipleAxesMoveCompleteAsync(
        int timeoutMs,
        CancellationToken ct = default,
        params (int axisNumber, double targetPosition)[] axes)
    {
        if (axes == null || axes.Length == 0) return true;

        var tasks = axes.Select(a =>
            WaitAxisMoveCompleteAsync(a.axisNumber, a.targetPosition, timeoutMs, 0.5, ct)
        ).ToArray();

        var results = await Task.WhenAll(tasks);
        return results.All(r => r);
    }

    public async Task<bool> WaitInputAsync(
        int inputNumber,
        bool expectedState,
        int timeoutMs = 5000,
        CancellationToken ct = default)
    {
        var startTime = DateTime.Now;

        while (!ct.IsCancellationRequested)
        {
            if (GetInput(inputNumber) == expectedState)
            {
                return true;
            }

            if ((DateTime.Now - startTime).TotalMilliseconds >= timeoutMs)
            {
                _logger.LogWarning("等待 IN{Input}={State} 超時", inputNumber, expectedState);
                return false;
            }

            await Task.Delay(PollingIntervalMs, ct);
        }

        return false;
    }

    #endregion

    public void Dispose()
    {
        StopPolling();
        GC.SuppressFinalize(this);
    }
}
