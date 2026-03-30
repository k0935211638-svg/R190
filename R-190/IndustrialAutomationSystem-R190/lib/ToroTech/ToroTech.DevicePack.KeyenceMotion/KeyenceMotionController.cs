using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ToroTech.Core.Application;
using ToroTech.Core.Domain;

namespace ToroTech.DevicePack.KeyenceMotion;

/// <summary>
/// Keyence KV-8000 PLC 軸控制器 - 實現 IMotionController
/// 支援 N 軸控制系統，使用 MC 功能塊
/// </summary>
public class KeyenceMotionController : IMotionController, IDisposable
{
    private readonly ILogger<KeyenceMotionController> _logger;
    private readonly KeyenceMotionOptions _options;

    private TcpClient? _tcpClient;
    private NetworkStream? _networkStream;
    private readonly SemaphoreSlim _ioLock = new(1, 1);

    // 共用連線委派 (由 KeyenceKvPlcController 提供)
    private readonly Func<string, Task<string>>? _sharedSendCommand;
    private readonly Func<bool>? _sharedIsConnected;
    private bool UseSharedConnection => _sharedSendCommand != null;

    // 位置快取
    private readonly Dictionary<int, double> _lastPositions = new();

    // 軸參數快取
    private readonly Dictionary<int, AxisParameter> _axisParameters = new();

    // 軸級移動鎖（防止同一軸的 MoveAbsolute 交錯寫暫存器導致 Enable 上升緣遺失）
    private readonly Dictionary<int, SemaphoreSlim> _axisMovelocks = new();

    // 輪詢服務
    private PlcPollingService? _pollingService;
    private readonly ILogger<PlcPollingService> _pollingLogger;

    public string DeviceName => "KeyenceMotionController";
    public DeviceType DeviceType => DeviceType.MotionController;
    public bool IsConnected => UseSharedConnection
        ? (_sharedIsConnected?.Invoke() ?? false)
        : _tcpClient?.Connected == true;
    public int AxisCount => _options.AxisCount;
    public IPlcPollingService? PollingService => _pollingService;

    public event EventHandler<AxisStatusChangedEventArgs>? AxisStatusChanged;
    public event EventHandler<AxisPositionChangedEventArgs>? AxisPositionChanged;
    public event EventHandler<DeviceConnectionEventArgs>? ConnectionStateChanged;

    public KeyenceMotionController(
        ILogger<KeyenceMotionController> logger,
        ILogger<PlcPollingService> pollingLogger,
        IOptions<KeyenceMotionOptions> options)
    {
        _logger = logger;
        _pollingLogger = pollingLogger;
        _options = options.Value;
        InitializeAxisCache();
    }

    /// <summary>
    /// 共用 TCP 連線的建構子 - 透過 PLC Controller 的 SendRawCommandAsync 發送指令
    /// </summary>
    public KeyenceMotionController(
        ILogger<KeyenceMotionController> logger,
        ILogger<PlcPollingService> pollingLogger,
        IOptions<KeyenceMotionOptions> options,
        Func<string, Task<string>> sharedSendCommand,
        Func<bool> sharedIsConnected)
    {
        _logger = logger;
        _pollingLogger = pollingLogger;
        _options = options.Value;
        _sharedSendCommand = sharedSendCommand;
        _sharedIsConnected = sharedIsConnected;
        InitializeAxisCache();
        _logger.LogInformation("MotionController 使用共用 PLC TCP 連線");
    }

    private void InitializeAxisCache()
    {
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            _lastPositions[i] = 0;
            _axisParameters[i] = new AxisParameter
            {
                AxisNumber = i,
                AccelerationTime = 1000,
                DecelerationTime = 1000
            };
        }

        foreach (var param in _options.AxisParameters)
        {
            if (param.AxisNumber >= 1 && param.AxisNumber <= _options.AxisCount)
            {
                _axisParameters[param.AxisNumber] = new AxisParameter
                {
                    AxisNumber = param.AxisNumber,
                    AxisName = param.AxisName,
                    Speed = param.DefaultSpeed,
                    AccelerationTime = param.AccelerationTime,
                    DecelerationTime = param.DecelerationTime,
                    JogSpeed = param.JogSpeed,
                    HomeSpeed = param.HomeSpeed,
                    Enabled = param.Enabled
                };
            }
        }
    }

    #region 連線管理

    public async Task<Result<bool>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (UseSharedConnection)
            {
                // 使用共用連線 - 不建立 TCP，檢查 PLC 是否已連線
                if (!IsConnected)
                    return Result.Failure<bool>("PLC 尚未連線，請先連接 PLC Controller");
                _logger.LogInformation("MotionController 透過共用 PLC 連線初始化...");
            }
            else
            {
                // 獨立連線模式
                if (!IsConnected)
                {
                    _tcpClient = new TcpClient
                    {
                        ReceiveTimeout = _options.ConnectionTimeoutMs,
                        SendTimeout = _options.ConnectionTimeoutMs
                    };

                    await _tcpClient.ConnectAsync(_options.IpAddress, _options.Port, cancellationToken);
                    _networkStream = _tcpClient.GetStream();
                }
            }

            // 檢查 PLC 狀態
            string plcMode = await SendCommandAsync("?M");
            if (string.IsNullOrEmpty(plcMode) || !plcMode.Contains("1"))
            {
                return Result.Failure<bool>("PLC 未在 RUN 模式");
            }

            // 初始化所有軸參數
            _logger.LogInformation("初始化 {AxisCount} 軸參數...", _options.AxisCount);
            await InitializeAllAxesAsync();

            // 啟動輪詢服務
            InitializePollingService();
            _pollingService?.StartPolling();

            ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(
                DeviceName, DeviceType, true));

            _logger.LogInformation("已連接到 {IP}:{Port}", _options.IpAddress, _options.Port);
            return Result.Success(true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "PLC 連接失敗");
            return Result.Failure<bool>($"PLC 連接失敗: {ex.Message}");
        }
    }

    public async Task DisconnectAsync()
    {
        try
        {
            if (_pollingService != null)
                await _pollingService.StopPollingAsync();
            _pollingService?.Dispose();
            _pollingService = null;

            if (!UseSharedConnection)
            {
                // 只有獨立連線模式才關閉 TCP
                _networkStream?.Close();
                _tcpClient?.Close();
                _networkStream?.Dispose();
                _tcpClient?.Dispose();
                _networkStream = null;
                _tcpClient = null;
            }

            ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(
                DeviceName, DeviceType, false));

            _logger.LogInformation("MotionController 已中斷");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "中斷連接錯誤");
        }
    }

    private void InitializePollingService()
    {
        if (_pollingService != null)
        {
            _pollingService.StopPolling();
            _pollingService.Dispose();
        }

        _pollingService = new PlcPollingService(
            _pollingLogger,
            SendCommandAsync,
            () => IsConnected,
            _options
        );

        _logger.LogInformation("PLC 輪詢服務已初始化");
    }

    #endregion

    #region Servo 控制

    public async Task<Result> ServoOnAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            var mc = _options.McAddresses;

            // 設定 MC_GetStatus 參數
            int getStatusBase = mc.McGetStatusBase + (axisNumber - 1) * mc.McGetStatusAxisOffset;
            await SendCommandAsync($"WRS EM{getStatusBase} 0001 0001");
            await SendCommandAsync($"WRS EM{getStatusBase + 1} 0001 {axisNumber:D4}");

            // 設定 MC_Power 參數
            int powerBase = mc.McPowerBase + (axisNumber - 1) * mc.McPowerAxisOffset;

            var unitResult = await SendCommandAsync($"WRS EM{powerBase} 0001 0001");
            if (unitResult.Contains("E")) return Result.Failure($"UnitNo 設定失敗: {unitResult}");

            var axisResult = await SendCommandAsync($"WRS EM{powerBase + 1} 0001 {axisNumber:D4}");
            if (axisResult.Contains("E")) return Result.Failure($"AxisNo 設定失敗: {axisResult}");

            var enableResult = await SendCommandAsync($"WRS EM{powerBase + 3} 0001 0001");
            if (enableResult.Contains("E")) return Result.Failure($"Servo 啟動失敗: {enableResult}");

            // 等待 PLC 完成 Servo ON（最多等待 3 秒）
            for (int retry = 0; retry < 6; retry++)
            {
                await Task.Delay(500, ct);

                string actualStatusCmd = $"RDS EM{getStatusBase + 4} 0001";
                string actualStatus = await SendCommandAsync(actualStatusCmd);

                if (!string.IsNullOrEmpty(actualStatus) && ushort.TryParse(actualStatus.Trim(), out ushort statusValue))
                {
                    // 檢查 bit 13 (XSvOn)
                    if ((statusValue & 0x2000) != 0)
                    {
                        return Result.Success();
                    }
                }
            }

            return Result.Failure($"軸{axisNumber} Servo ON 失敗 - 未能確認啟動狀態");
        }
        catch (Exception ex)
        {
            return Result.Failure($"Servo ON 錯誤: {ex.Message}");
        }
    }

    public async Task<Result> ServoOffAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            var mc = _options.McAddresses;
            int powerBase = mc.McPowerBase + (axisNumber - 1) * mc.McPowerAxisOffset;

            string result = await SendCommandAsync($"WRS EM{powerBase + 3} 0001 0000");
            return result.Contains("E")
                ? Result.Failure($"軸{axisNumber} Servo OFF 失敗: {result}")
                : Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"Servo OFF 錯誤: {ex.Message}");
        }
    }

    public async Task<Result> AllServoOnAsync(CancellationToken ct = default)
    {
        var results = new List<string>();
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            var result = await ServoOnAsync(i, ct);
            if (!result.IsSuccess)
                results.Add($"軸{i}: {result.Error}");
        }

        return results.Count == 0
            ? Result.Success()
            : Result.Failure($"部分軸 Servo ON 失敗: {string.Join(", ", results)}");
    }

    public async Task<Result> AllServoOffAsync(CancellationToken ct = default)
    {
        var results = new List<string>();
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            var result = await ServoOffAsync(i, ct);
            if (!result.IsSuccess)
                results.Add($"軸{i}: {result.Error}");
        }

        return results.Count == 0
            ? Result.Success()
            : Result.Failure($"部分軸 Servo OFF 失敗: {string.Join(", ", results)}");
    }

    #endregion

    #region 運動控制

    public async Task<Result> JogAsync(int axisNumber, double distance, double speed = 0, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            var mc = _options.McAddresses;
            int baseAddr = mc.McMoveRelativeBase + (axisNumber - 1) * mc.McMoveRelativeAxisOffset;

            // 先清除 Enable
            var clearResult = await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0000");
            if (clearResult.Contains("E"))
                return Result.Failure($"清除 Enable 失敗: {clearResult}");
            await Task.Delay(50, ct);

            // 等待軸 idle（Busy bit = 0）
            int axisStatusBaseAddr = mc.McGetStatusBase + (axisNumber - 1) * mc.McGetStatusAxisOffset;
            var busyWaitSw = System.Diagnostics.Stopwatch.StartNew();
            while (busyWaitSw.ElapsedMilliseconds < 5000)
            {
                var busyResult = await SendCommandAsync($"RDS EM{axisStatusBaseAddr + 4} 1");
                if (ushort.TryParse(busyResult?.Trim(), out ushort axisStatus)
                    && (axisStatus & 0x0008) == 0)
                {
                    break;
                }
                await Task.Delay(50, ct);
            }

            // 設定 UnitNo = 1
            await SendCommandAsync($"WRS EM{baseAddr} 0001 0001");

            // 設定 AxisNo
            await SendCommandAsync($"WRS EM{baseAddr + 1} 0001 {axisNumber:D4}");

            // 轉換距離 (mm to pulse)
            int distancePulse = (int)(distance * _options.PulsePerMm);

            uint unsignedDistance = (uint)distancePulse;
            ushort lowWord = (ushort)(unsignedDistance & 0xFFFF);
            ushort highWord = (ushort)((unsignedDistance >> 16) & 0xFFFF);

            string distCmd = $"WRS EM{baseAddr + 4} 0002 {lowWord:D4} {highWord:D4}";
            var distResult = await SendCommandAsync(distCmd);
            if (distResult.Contains("E"))
            {
                return Result.Failure($"JOG 距離設定失敗: {distResult}");
            }

            // 寫入速度
            var axisParam = _axisParameters.TryGetValue(axisNumber, out var param) ? param : null;
            int jogSpeed = (speed > 0) ? (int)(speed * _options.PulsePerMm / 60) : (int)(axisParam?.JogSpeed ?? 5000);

            ushort speedLow = (ushort)(jogSpeed & 0xFFFF);
            ushort speedHigh = (ushort)((jogSpeed >> 16) & 0xFFFF);
            string speedCmd = $"WRS EM{baseAddr + 6} 0002 {speedLow:D4} {speedHigh:D4}";
            var speedResult = await SendCommandAsync(speedCmd);
            if (speedResult.Contains("E"))
            {
                return Result.Failure($"JOG 速度設定失敗: {speedResult}");
            }

            // 設定加減速時間
            int accTime = axisParam?.AccelerationTime ?? 1000;
            int decTime = axisParam?.DecelerationTime ?? 1000;
            ushort accTimeLow = (ushort)(accTime & 0xFFFF);
            ushort accTimeHigh = (ushort)((accTime >> 16) & 0xFFFF);
            ushort decTimeLow = (ushort)(decTime & 0xFFFF);
            ushort decTimeHigh = (ushort)((decTime >> 16) & 0xFFFF);
            await SendCommandAsync($"WRS EM{baseAddr + 8} 0002 {accTimeLow:D4} {accTimeHigh:D4}");
            await SendCommandAsync($"WRS EM{baseAddr + 10} 0002 {decTimeLow:D4} {decTimeHigh:D4}");

            _logger.LogInformation("軸{Axis} JOG: dist={Dist}mm, speed={Speed}, acc={Acc}ms, dec={Dec}ms",
                axisNumber, distance, jogSpeed, accTime, decTime);

            // 觸發移動
            string enableCmd = $"WRS EM{baseAddr + 3} 0001 0001";
            var enableResult = await SendCommandAsync(enableCmd);
            if (enableResult.Contains("E"))
            {
                return Result.Failure($"JOG 觸發失敗: {enableResult}");
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"JOG 錯誤: {ex.Message}");
        }
    }

    /// <summary>取得軸級移動鎖（lazy 建立）</summary>
    private SemaphoreSlim GetAxisMoveLock(int axisNumber)
    {
        lock (_axisMovelocks)
        {
            if (!_axisMovelocks.TryGetValue(axisNumber, out var sem))
            {
                sem = new SemaphoreSlim(1, 1);
                _axisMovelocks[axisNumber] = sem;
            }
            return sem;
        }
    }

    public async Task<Result> MoveAbsoluteAsync(int axisNumber, double position, double speed, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        // ★ 軸級鎖：防止同一軸的 MoveAbsolute 交錯寫暫存器（PrePosition vs 主流程）
        var axisLock = GetAxisMoveLock(axisNumber);
        await axisLock.WaitAsync(ct);
        try
        {
            var mc = _options.McAddresses;
            int baseAddr = mc.McMoveAbsoluteBase + (axisNumber - 1) * mc.McMoveAbsoluteAxisOffset;

            // 轉換位置和速度 (mm to pulse, mm/min to pulse/sec)
            int positionPulse = (int)(position * _options.PulsePerMm);
            int speedPulse = (int)(speed * _options.PulsePerMm / 60);

            // 先清除 Enable
            var clearResult = await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0000");
            if (clearResult.Contains("E"))
            {
                return Result.Failure($"清除 Enable 失敗: {clearResult}");
            }

            // 輪詢等待 MC FB Busy bit = 0（軸完全停止後才寫入新參數）
            int axisStatusBaseAddr = mc.McGetStatusBase + (axisNumber - 1) * mc.McGetStatusAxisOffset;
            var busyWaitSw = System.Diagnostics.Stopwatch.StartNew();
            while (busyWaitSw.ElapsedMilliseconds < 5000)
            {
                var busyResult = await SendCommandAsync($"RDS EM{axisStatusBaseAddr + 4} 1");
                if (ushort.TryParse(busyResult?.Trim(), out ushort axisStatus)
                    && (axisStatus & 0x0008) == 0)
                {
                    _logger.LogDebug("軸{Axis} MC FB 已 idle（等待 {Ms}ms）",
                        axisNumber, busyWaitSw.ElapsedMilliseconds);
                    break;
                }
                await Task.Delay(50, ct);
            }
            if (busyWaitSw.ElapsedMilliseconds >= 5000)
            {
                _logger.LogWarning("軸{Axis} MC FB 5s 仍為 Busy，強制繼續", axisNumber);
            }

            // 設定 UnitNo = 1
            await SendCommandAsync($"WRS EM{baseAddr} 0001 0001");

            // 設定 AxisNo
            await SendCommandAsync($"WRS EM{baseAddr + 1} 0001 {axisNumber:D4}");

            // 設定 32 位元目標位置
            ushort posLow = (ushort)(positionPulse & 0xFFFF);
            ushort posHigh = (ushort)((positionPulse >> 16) & 0xFFFF);
            var posResult = await SendCommandAsync($"WRS EM{baseAddr + 4} 0002 {posLow:D4} {posHigh:D4}");
            if (posResult.Contains("E"))
            {
                return Result.Failure($"設定位置失敗: {posResult}");
            }

            // 設定 32 位元速度
            ushort speedLow = (ushort)(speedPulse & 0xFFFF);
            ushort speedHigh = (ushort)((speedPulse >> 16) & 0xFFFF);
            var speedResult = await SendCommandAsync($"WRS EM{baseAddr + 6} 0002 {speedLow:D4} {speedHigh:D4}");
            if (speedResult.Contains("E"))
            {
                return Result.Failure($"設定速度失敗: {speedResult}");
            }

            // 設定加減速時間
            var axisParam = _axisParameters.TryGetValue(axisNumber, out var param) ? param : null;
            int accTime = axisParam?.AccelerationTime ?? 1000;
            int decTime = axisParam?.DecelerationTime ?? 1000;
            _logger.LogInformation("軸{Axis} MoveAbsolute: pos={Pos}mm, speed={Speed}mm/min, acc={Acc}ms, dec={Dec}ms",
                axisNumber, position, speed, accTime, decTime);

            ushort accTimeLow = (ushort)(accTime & 0xFFFF);
            ushort accTimeHigh = (ushort)((accTime >> 16) & 0xFFFF);
            ushort decTimeLow = (ushort)(decTime & 0xFFFF);
            ushort decTimeHigh = (ushort)((decTime >> 16) & 0xFFFF);

            await SendCommandAsync($"WRS EM{baseAddr + 8} 0002 {accTimeLow:D4} {accTimeHigh:D4}");
            await SendCommandAsync($"WRS EM{baseAddr + 10} 0002 {decTimeLow:D4} {decTimeHigh:D4}");

            // 觸發移動
            var enableResult = await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0001");
            if (enableResult.Contains("E"))
            {
                return Result.Failure($"觸發移動失敗: {enableResult}");
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"絕對移動錯誤: {ex.Message}");
        }
        finally
        {
            axisLock.Release();
        }
    }

    public async Task<bool> WaitMoveCompleteAsync(int axisNumber, double targetPosition, int timeoutMs = 30000, CancellationToken ct = default)
    {
        if (_pollingService != null && _pollingService.IsPolling)
        {
            _logger.LogDebug("軸{Axis} 使用 PollingService 等待完成", axisNumber);
            return await _pollingService.WaitAxisMoveCompleteAsync(
                axisNumber, targetPosition, timeoutMs, 0.5, ct);
        }

        // 備援邏輯
        return await WaitMoveCompleteAsyncLegacy(axisNumber, targetPosition, timeoutMs, ct);
    }

    private async Task<bool> WaitMoveCompleteAsyncLegacy(int axisNumber, double targetPosition, int timeoutMs, CancellationToken ct)
    {
        var mc = _options.McAddresses;
        int baseAddr = mc.McMoveAbsoluteBase + (axisNumber - 1) * mc.McMoveAbsoluteAxisOffset;
        int axisStatusBaseAddr = mc.McGetStatusBase + (axisNumber - 1) * mc.McGetStatusAxisOffset;

        const double positionTolerance = 0.5;
        int stableDoneCount = 0;
        int stableIdleCount = 0;
        int checkInterval = 100;
        int totalElapsed = 0;
        double lastPosition = double.MinValue;
        int maxIdleTimeMs = 5000;

        while (!ct.IsCancellationRequested)
        {
            // 讀取 MC 狀態
            string statusResult = await SendCommandAsync($"RDS EM{baseAddr + 12} 1");
            int statusWord = 0;
            if (!string.IsNullOrEmpty(statusResult))
            {
                string cleanResult = statusResult.Replace("\r", "").Replace("\n", "").Trim();
                if (!int.TryParse(cleanResult, out statusWord))
                {
                    int.TryParse(cleanResult, System.Globalization.NumberStyles.HexNumber, null, out statusWord);
                }
            }

            bool isDone = (statusWord & 0x02) != 0;

            // 讀取軸狀態
            string axisStatusResult = await SendCommandAsync($"RDS EM{axisStatusBaseAddr + 4} 1");
            bool isAxisBusy = false;
            if (!string.IsNullOrEmpty(axisStatusResult) && ushort.TryParse(axisStatusResult.Trim(), out ushort axisStatusWord))
            {
                isAxisBusy = (axisStatusWord & 0x0008) != 0;
            }

            // 讀取位置
            var posResult = await GetAxisPositionAsync(axisNumber, ct);
            double currentPosition = posResult.IsSuccess ? posResult.Value : lastPosition;
            bool isMoving = lastPosition != double.MinValue && Math.Abs(currentPosition - lastPosition) > 0.01;
            lastPosition = currentPosition;

            // 判斷完成
            bool positionReached = Math.Abs(currentPosition - targetPosition) <= positionTolerance;
            bool isExecuting = isAxisBusy || isMoving;

            if ((isDone || positionReached) && !isExecuting)
            {
                stableDoneCount++;
                if (stableDoneCount >= 3)
                {
                    _logger.LogInformation("軸{Axis} 移動完成 (位置: {Pos:F2}, 目標: {Target:F2})",
                        axisNumber, currentPosition, targetPosition);
                    return true;
                }
            }
            else
            {
                stableDoneCount = 0;
            }

            // 軸停止但未到位
            if (!isExecuting && !positionReached)
            {
                stableIdleCount += checkInterval;
                if (stableIdleCount >= maxIdleTimeMs)
                {
                    _logger.LogWarning("軸{Axis} 移動失敗 - 軸已停止但未到達目標", axisNumber);
                    return false;
                }
            }
            else
            {
                stableIdleCount = 0;
            }

            // 安全超時
            if (totalElapsed >= 120000)
            {
                _logger.LogWarning("軸{Axis} 移動安全超時 (2分鐘)", axisNumber);
                return false;
            }

            await Task.Delay(checkInterval, ct);
            totalElapsed += checkInterval;
        }

        return false;
    }

    public async Task<Result> HomeAsync(int axisNumber, CancellationToken ct = default)
    {
        var param = _axisParameters.TryGetValue(axisNumber, out var p) ? p : null;
        int homeMode = 1;
        if (param != null)
        {
            // 從配置取得 home mode
            var config = _options.AxisParameters.FirstOrDefault(x => x.AxisNumber == axisNumber);
            if (config != null)
                homeMode = config.HomeMode;
        }

        return await HomeAsync(axisNumber, homeMode, ct);
    }

    public async Task<Result> HomeAsync(int axisNumber, int homeMode, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            var mc = _options.McAddresses;
            int baseAddr = mc.McHomeBase + (axisNumber - 1) * mc.McHomeAxisOffset;

            _logger.LogInformation("軸{Axis} 原點復歸開始 - 基址: EM{Base}", axisNumber, baseAddr);

            // 先清除 Enable
            await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0000");
            await Task.Delay(50, ct);

            // 設定 MC_Home 參數
            await SendCommandAsync($"WRS EM{baseAddr} 0001 0001");       // UnitNo
            await Task.Delay(20, ct);
            await SendCommandAsync($"WRS EM{baseAddr + 1} 0001 {axisNumber:D4}"); // AxisNo
            await Task.Delay(20, ct);
            await SendCommandAsync($"WRS EM{baseAddr + 4} 0001 {homeMode:D4}");   // Mode
            await Task.Delay(20, ct);

            // 從配置讀取速度參數
            var axisConfig = _options.AxisParameters.FirstOrDefault(x => x.AxisNumber == axisNumber);
            int startSpeed = axisConfig?.HomeStartSpeed ?? 500;
            int creepSpeed = axisConfig?.HomeCreepSpeed ?? 500;
            int opSpeed = axisConfig?.HomeOpSpeed ?? 500;
            int accDecTime = axisConfig?.AccDecTime ?? 1000;

            _logger.LogInformation("軸{Axis} Home速度: Start={Start}, Creep={Creep}, Op={Op}, AccDec={AccDec}",
                axisNumber, startSpeed, creepSpeed, opSpeed, accDecTime);

            await SendCommandAsync($"WRS EM{baseAddr + 6} 0002 {startSpeed:D4} 0000");  // StartSpeed
            await Task.Delay(20, ct);
            await SendCommandAsync($"WRS EM{baseAddr + 8} 0002 {creepSpeed:D4} 0000");  // CreepSpeed
            await Task.Delay(20, ct);
            await SendCommandAsync($"WRS EM{baseAddr + 10} 0002 {opSpeed:D4} 0000");    // OpSpeed
            await Task.Delay(20, ct);
            await SendCommandAsync($"WRS EM{baseAddr + 12} 0002 {accDecTime:D4} 0000"); // AccDecTime
            await Task.Delay(20, ct);
            await SendCommandAsync($"WRS EM{baseAddr + 14} 0002 0000 0000"); // Coordinate
            await Task.Delay(20, ct);

            // 清除 Complete 狀態
            await SendCommandAsync($"WRS EM{baseAddr + 16} 0001 0000");
            await Task.Delay(50, ct);

            // 觸發原點復歸
            await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0001");

            // 等待完成
            bool homeSuccess = await WaitHomeCompleteAsync(axisNumber, 60000, ct);

            // 清除 Enable
            await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0000");

            if (!homeSuccess)
            {
                _logger.LogWarning("軸{Axis} 原點復歸超時", axisNumber);
                return Result.Failure($"軸{axisNumber} 原點復歸超時");
            }

            // 自動歸零
            await ResetPositionAsync(axisNumber, ct);

            _logger.LogInformation("軸{Axis} 原點復歸完成", axisNumber);
            return Result.Success();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "軸{Axis} 原點復歸錯誤", axisNumber);
            return Result.Failure($"原點復歸錯誤: {ex.Message}");
        }
    }

    private async Task<bool> WaitHomeCompleteAsync(int axisNumber, int timeoutMs, CancellationToken ct)
    {
        var mc = _options.McAddresses;
        int homeBaseAddr = mc.McHomeBase + (axisNumber - 1) * mc.McHomeAxisOffset;
        string completeAddr = $"EM{homeBaseAddr + 16}";
        int statusBaseAddr = mc.McGetStatusBase + (axisNumber - 1) * mc.McGetStatusAxisOffset;

        int stableDoneCount = 0;
        int stableIdleCount = 0;
        int checkInterval = 1000;
        int totalElapsed = 0;
        double lastPosition = double.MinValue;
        int positionUnchangedCount = 0;
        int maxIdleTimeMs = 10000;

        while (!ct.IsCancellationRequested)
        {
            // 讀取 bOrigin_Complete 狀態
            string completeResult = await SendCommandAsync($"RDS {completeAddr} 1");
            int completeValue = 0;
            if (!string.IsNullOrEmpty(completeResult))
            {
                string cleanResult = completeResult.Replace("\r", "").Replace("\n", "").Trim();
                if (!int.TryParse(cleanResult, out completeValue))
                {
                    int.TryParse(cleanResult, System.Globalization.NumberStyles.HexNumber, null, out completeValue);
                }
            }

            // 讀取軸狀態
            string statusResult = await SendCommandAsync($"RDS EM{statusBaseAddr + 4} 1");
            bool isAxisBusy = false;
            if (!string.IsNullOrEmpty(statusResult) && ushort.TryParse(statusResult.Trim(), out ushort statusWord))
            {
                isAxisBusy = (statusWord & 0x0008) != 0;
            }

            // 讀取當前位置
            var posResult = await GetAxisPositionAsync(axisNumber, ct);
            double currentPosition = posResult.IsSuccess ? posResult.Value : lastPosition;
            bool isMoving = Math.Abs(currentPosition - lastPosition) > 0.01;

            if (lastPosition != double.MinValue && !isMoving)
            {
                positionUnchangedCount++;
            }
            else
            {
                positionUnchangedCount = 0;
            }
            lastPosition = currentPosition;

            // 判斷完成
            if (completeValue == 1)
            {
                stableDoneCount++;
                if (stableDoneCount >= 2)
                {
                    _logger.LogInformation("軸{Axis} 原點復歸完成確認 (耗時: {Time}s)", axisNumber, totalElapsed / 1000);
                    return true;
                }
            }
            else
            {
                stableDoneCount = 0;
            }

            bool isExecuting = isAxisBusy || isMoving || positionUnchangedCount < 3;

            if (isExecuting)
            {
                stableIdleCount = 0;
            }
            else
            {
                stableIdleCount += checkInterval;

                // 位置在原點附近，視為成功
                if (Math.Abs(currentPosition) <= 1.0 && stableIdleCount >= 2000)
                {
                    _logger.LogInformation("軸{Axis} 原點復歸完成 - 位置已在原點 ({Pos:F2}mm)", axisNumber, currentPosition);
                    return true;
                }

                if (stableIdleCount >= maxIdleTimeMs)
                {
                    if (Math.Abs(currentPosition) > 1.0)
                    {
                        _logger.LogWarning("軸{Axis} 原點復歸失敗 - 軸已停止但未完成，位置: {Pos:F2}mm", axisNumber, currentPosition);
                        return false;
                    }
                    else
                    {
                        return true;
                    }
                }
            }

            if (totalElapsed >= 300000)
            {
                _logger.LogWarning("軸{Axis} 原點復歸安全超時 (5分鐘)", axisNumber);
                return false;
            }

            await Task.Delay(checkInterval, ct);
            totalElapsed += checkInterval;
        }

        return false;
    }

    public async Task<Result> StopAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            var mc = _options.McAddresses;
            // 使用 MC_MoveRelative Enable 地址清除
            int baseAddr = mc.McMoveRelativeBase + (axisNumber - 1) * mc.McMoveRelativeAxisOffset;
            await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0000");

            // 同時清除 MC_MoveAbsolute Enable
            int absBaseAddr = mc.McMoveAbsoluteBase + (axisNumber - 1) * mc.McMoveAbsoluteAxisOffset;
            await SendCommandAsync($"WRS EM{absBaseAddr + 3} 0001 0000");

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"停止錯誤: {ex.Message}");
        }
    }

    public async Task<Result> StopAllAsync(CancellationToken ct = default)
    {
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            await StopAsync(i, ct);
        }
        return Result.Success();
    }

    public async Task<Result> ResetPositionAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            var mc = _options.McAddresses;
            int powerBase = mc.McPowerBase + (axisNumber - 1) * mc.McPowerAxisOffset;
            string resetAddr = $"EM{powerBase + 5}";

            await SendCommandAsync($"WRS {resetAddr} 0001 0001");
            await Task.Delay(50, ct);
            await SendCommandAsync($"WRS {resetAddr} 0001 0000");

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"數值清零錯誤: {ex.Message}");
        }
    }

    #endregion

    #region 多軸同步移動

    public async Task<Result> MoveMultipleAxesSyncAsync(params (int axisNumber, double position, double speed)[] moves)
    {
        if (moves == null || moves.Length == 0)
            return Result.Failure("沒有指定要移動的軸");

        try
        {
            var mc = _options.McAddresses;
            var enableAddresses = new List<string>();

            // 第一階段：設定所有軸的參數
            foreach (var (axisNumber, position, speed) in moves)
            {
                if (!ValidateAxisNumber(axisNumber))
                {
                    return Result.Failure($"無效的軸號: {axisNumber}");
                }

                int baseAddr = mc.McMoveAbsoluteBase + (axisNumber - 1) * mc.McMoveAbsoluteAxisOffset;

                int positionPulse = (int)(position * _options.PulsePerMm);
                int speedPulse = (int)(speed * _options.PulsePerMm / 60);

                // 先清除 Enable
                var clearResult = await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0000");
                if (clearResult.Contains("E"))
                {
                    return Result.Failure($"軸{axisNumber} 清除 Enable 失敗: {clearResult}");
                }

                await SendCommandAsync($"WRS EM{baseAddr} 0001 0001");
                await SendCommandAsync($"WRS EM{baseAddr + 1} 0001 {axisNumber:D4}");

                ushort posLow = (ushort)(positionPulse & 0xFFFF);
                ushort posHigh = (ushort)((positionPulse >> 16) & 0xFFFF);
                await SendCommandAsync($"WRS EM{baseAddr + 4} 0002 {posLow:D4} {posHigh:D4}");

                ushort speedLow = (ushort)(speedPulse & 0xFFFF);
                ushort speedHigh = (ushort)((speedPulse >> 16) & 0xFFFF);
                await SendCommandAsync($"WRS EM{baseAddr + 6} 0002 {speedLow:D4} {speedHigh:D4}");

                var axisParam = _axisParameters.TryGetValue(axisNumber, out var param) ? param : null;
                int accTime = axisParam?.AccelerationTime ?? 1000;
                int decTime = axisParam?.DecelerationTime ?? 1000;

                ushort accTimeLow = (ushort)(accTime & 0xFFFF);
                ushort accTimeHigh = (ushort)((accTime >> 16) & 0xFFFF);
                ushort decTimeLow = (ushort)(decTime & 0xFFFF);
                ushort decTimeHigh = (ushort)((decTime >> 16) & 0xFFFF);

                await SendCommandAsync($"WRS EM{baseAddr + 8} 0002 {accTimeLow:D4} {accTimeHigh:D4}");
                await SendCommandAsync($"WRS EM{baseAddr + 10} 0002 {decTimeLow:D4} {decTimeHigh:D4}");

                enableAddresses.Add($"EM{baseAddr + 3}");
            }

            // 第二階段：暫停輪詢，同時觸發所有軸
            if (_pollingService != null)
            {
                await _pollingService.ExecuteWithPausedPollingAsync(async () =>
                {
                    _logger.LogInformation("同步觸發 {Count} 個軸的移動: {Axes}",
                        moves.Length, string.Join(", ", moves.Select(m => $"軸{m.axisNumber}")));

                    foreach (var addr in enableAddresses)
                    {
                        await SendCommandAsync($"WRS {addr} 0001 0001");
                    }
                });
            }
            else
            {
                foreach (var addr in enableAddresses)
                {
                    await SendCommandAsync($"WRS {addr} 0001 0001");
                }
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"多軸同步移動錯誤: {ex.Message}");
        }
    }

    public async Task<bool> WaitMultipleMoveCompleteAsync(int timeoutMs, params (int axisNumber, double targetPosition)[] waits)
    {
        if (waits == null || waits.Length == 0)
            return true;

        var waitTasks = waits.Select(w =>
            WaitMoveCompleteAsync(w.axisNumber, w.targetPosition, timeoutMs, CancellationToken.None)
        ).ToArray();

        var results = await Task.WhenAll(waitTasks);

        for (int i = 0; i < results.Length; i++)
        {
            if (!results[i])
            {
                _logger.LogWarning("軸{Axis} 移動等待失敗", waits[i].axisNumber);
                return false;
            }
        }

        return true;
    }

    #endregion

    #region 點位移動

    public async Task<Result> MoveToPositionAsync(double[] positions, double speed, CancellationToken ct = default)
    {
        if (positions == null || positions.Length == 0)
            return Result.Failure("位置陣列為空");

        if (positions.Length != _options.AxisCount)
            return Result.Failure($"位置數量 ({positions.Length}) 不符合軸數 ({_options.AxisCount})");

        try
        {
            var moves = positions
                .Select((pos, idx) => (axisNumber: idx + 1, position: pos, speed))
                .ToArray();

            return await MoveMultipleAxesSyncAsync(moves);
        }
        catch (Exception ex)
        {
            return Result.Failure($"點位移動錯誤: {ex.Message}");
        }
    }

    #endregion

    #region 狀態讀取

    public async Task<Result<double>> GetAxisPositionAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure<double>("無效的軸號");

        try
        {
            var mc = _options.McAddresses;
            int baseAddr = mc.McGetStatusBase + (axisNumber - 1) * mc.McGetStatusAxisOffset;
            string posAddr = $"EM{baseAddr + 16}";

            string result = await SendCommandAsync($"RDS {posAddr} 2");

            if (string.IsNullOrEmpty(result) || result.Contains("E"))
            {
                return Result.Success(_lastPositions[axisNumber]);
            }

            string[] values = result.Trim().Split(' ');
            if (values.Length >= 2)
            {
                if (int.TryParse(values[0], out int lowWord) && int.TryParse(values[1], out int highWord))
                {
                    int position = (highWord << 16) | (lowWord & 0xFFFF);
                    if ((highWord & 0x8000) != 0)
                    {
                        position |= unchecked((int)0xFFFF0000);
                    }

                    double positionMm = position / _options.PulsePerMm;
                    _lastPositions[axisNumber] = positionMm;

                    AxisPositionChanged?.Invoke(this, new AxisPositionChangedEventArgs
                    {
                        AxisNumber = axisNumber,
                        Position = positionMm
                    });

                    return Result.Success(positionMm);
                }
            }

            return Result.Success(_lastPositions[axisNumber]);
        }
        catch (Exception ex)
        {
            return Result.Failure<double>($"讀取位置錯誤: {ex.Message}");
        }
    }

    public async Task<Result<AxisStatus>> GetAxisStatusAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure<AxisStatus>("無效的軸號");

        try
        {
            var mc = _options.McAddresses;
            int baseAddr = mc.McGetStatusBase + (axisNumber - 1) * mc.McGetStatusAxisOffset;
            string statusAddr = $"EM{baseAddr + 4}";

            string result = await SendCommandAsync($"RDS {statusAddr} 1");

            var status = new AxisStatus
            {
                AxisNumber = axisNumber,
                AxisName = GetAxisName(axisNumber),
                PulsePerMm = _options.PulsePerMm
            };

            if (!string.IsNullOrEmpty(result) && !result.Contains("E"))
            {
                if (ushort.TryParse(result.Trim(), out ushort statusWord))
                {
                    status.ParseStatusWord(statusWord);
                }
            }

            // 讀取錯誤代碼
            try
            {
                string errResult = await SendCommandAsync($"RDS EM{baseAddr + 5} 6");
                if (!string.IsNullOrEmpty(errResult) && !errResult.Contains("E"))
                {
                    var errValues = errResult.Trim().Split(' ');
                    if (errValues.Length >= 6)
                    {
                        if (ushort.TryParse(errValues[0], out ushort unitErrID)) status.UnitErrID = unitErrID;
                        if (ushort.TryParse(errValues[1], out ushort unitErrDetail1)) status.UnitErrDetail1 = unitErrDetail1;
                        if (ushort.TryParse(errValues[2], out ushort unitErrDetail2)) status.UnitErrDetail2 = unitErrDetail2;
                        if (ushort.TryParse(errValues[3], out ushort axErrID)) status.AxErrID = axErrID;
                        if (ushort.TryParse(errValues[4], out ushort axWarnID)) status.AxWarnID = axWarnID;
                        if (ushort.TryParse(errValues[5], out ushort drvAlmID)) status.DrvAlmID = drvAlmID;
                    }
                }
            }
            catch { }

            // 讀取位置
            var posResult = await GetAxisPositionAsync(axisNumber, ct);
            if (posResult.IsSuccess)
            {
                status.CurCrd = (int)(posResult.Value * _options.PulsePerMm);
            }

            AxisStatusChanged?.Invoke(this, new AxisStatusChangedEventArgs
            {
                AxisNumber = axisNumber,
                Status = status
            });

            return Result.Success(status);
        }
        catch (Exception ex)
        {
            return Result.Failure<AxisStatus>($"讀取狀態錯誤: {ex.Message}");
        }
    }

    public async Task<Result<Dictionary<int, double>>> GetAllPositionsAsync(CancellationToken ct = default)
    {
        var positions = new Dictionary<int, double>();

        for (int axis = 1; axis <= _options.AxisCount; axis++)
        {
            var result = await GetAxisPositionAsync(axis, ct);
            positions[axis] = result.IsSuccess ? result.Value : _lastPositions[axis];
        }

        return Result.Success(positions);
    }

    public async Task<Result<Dictionary<int, AxisStatus>>> GetAllStatusAsync(CancellationToken ct = default)
    {
        var statuses = new Dictionary<int, AxisStatus>();

        for (int axis = 1; axis <= _options.AxisCount; axis++)
        {
            var result = await GetAxisStatusAsync(axis, ct);
            if (result.IsSuccess)
            {
                statuses[axis] = result.Value;
            }
        }

        return Result.Success(statuses);
    }

    #endregion

    #region 參數設定

    public async Task<Result> SetAxisParameterAsync(int axisNumber, AxisParameter parameter, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            _axisParameters[axisNumber] = parameter;

            // 這裡可以擴展寫入 PLC 的參數設定邏輯
            _logger.LogInformation("軸{Axis} 參數已設定 (加速: {Acc}ms, 減速: {Dec}ms)",
                axisNumber, parameter.AccelerationTime, parameter.DecelerationTime);

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"設定參數錯誤: {ex.Message}");
        }
    }

    public async Task<Result> InitializeAxisParametersAsync(List<AxisParameter> parameters, CancellationToken ct = default)
    {
        foreach (var param in parameters)
        {
            var result = await SetAxisParameterAsync(param.AxisNumber, param, ct);
            if (!result.IsSuccess)
            {
                return Result.Failure($"初始化參數失敗: {result.Error}");
            }
        }

        return Result.Success();
    }

    private async Task<Result> InitializeAllAxesAsync()
    {
        try
        {
            var mc = _options.McAddresses;

            for (int axis = 1; axis <= _options.AxisCount; axis++)
            {
                int baseAddr = mc.McMoveRelativeBase + (axis - 1) * mc.McMoveRelativeAxisOffset;

                // 速度設定: 1000 mm/min → pulse/sec
                int speedPulse = (int)(1000 * _options.PulsePerMm / 60);

                await SendCommandAsync($"WRS EM{baseAddr} 0001 0001");
                await SendCommandAsync($"WRS EM{baseAddr + 1} 0001 {axis:D4}");

                ushort speedLow = (ushort)(speedPulse & 0xFFFF);
                ushort speedHigh = (ushort)((speedPulse >> 16) & 0xFFFF);
                await SendCommandAsync($"WRS EM{baseAddr + 6} 0002 {speedLow:D4} {speedHigh:D4}");

                await SendCommandAsync($"WRS EM{baseAddr + 8} 0002 1000 0000");
                await SendCommandAsync($"WRS EM{baseAddr + 10} 0002 1000 0000");

                await Task.Delay(50);
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"全部軸初始化錯誤: {ex.Message}");
        }
    }

    #endregion

    #region 錯誤處理

    public async Task<Result> ClearAxisErrorAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        try
        {
            // MC_Reset 功能塊基址 (EM2600 系列)
            int baseAddr = 2600 + (axisNumber - 1) * 10;

            await SendCommandAsync($"WRS EM{baseAddr} 0001 0001");
            await SendCommandAsync($"WRS EM{baseAddr + 1} 0001 {axisNumber:D4}");
            await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0001");
            await Task.Delay(50, ct);
            await SendCommandAsync($"WRS EM{baseAddr + 3} 0001 0000");

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure($"清除錯誤失敗: {ex.Message}");
        }
    }

    public async Task<Result> ClearAllErrorsAsync(CancellationToken ct = default)
    {
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            await ClearAxisErrorAsync(i, ct);
            await Task.Delay(200, ct);
        }

        return Result.Success();
    }

    #endregion

    #region 私有方法

    private bool ValidateAxisNumber(int axisNumber)
    {
        return axisNumber >= 1 && axisNumber <= _options.AxisCount;
    }

    private string GetAxisName(int axisNumber)
    {
        var config = _options.AxisParameters.FirstOrDefault(x => x.AxisNumber == axisNumber);
        if (config != null && !string.IsNullOrEmpty(config.AxisName))
            return config.AxisName;

        return axisNumber switch
        {
            1 => "X",
            2 => "Y",
            3 => "Z1",
            4 => "Z2",
            _ => $"Axis{axisNumber}"
        };
    }

    private async Task<string> SendCommandAsync(string command)
    {
        // 共用連線模式 - 透過 PLC Controller 發送
        if (UseSharedConnection)
        {
            try
            {
                return await _sharedSendCommand!(command);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "共用連線發送命令錯誤: {Command}", command);
                return string.Empty;
            }
        }

        // 獨立連線模式
        if (_networkStream == null || !IsConnected)
        {
            return string.Empty;
        }

        await _ioLock.WaitAsync();
        try
        {
            string formattedCommand = _options.UseProtocolA ? command + "\r" : $"\x02{command}\x03";
            byte[] data = Encoding.ASCII.GetBytes(formattedCommand);
            await _networkStream.WriteAsync(data);
            await _networkStream.FlushAsync();

            return await ReceiveResponseAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "發送命令錯誤: {Command}", command);
            return string.Empty;
        }
        finally
        {
            _ioLock.Release();
        }
    }

    private async Task<string> ReceiveResponseAsync()
    {
        var buffer = new byte[4096];
        var response = new List<byte>();
        DateTime timeout = DateTime.Now.AddMilliseconds(_options.CommandTimeoutMs);

        while (DateTime.Now < timeout)
        {
            if (_networkStream?.DataAvailable == true)
            {
                int bytesRead = await _networkStream.ReadAsync(buffer);
                for (int i = 0; i < bytesRead; i++)
                {
                    response.Add(buffer[i]);

                    if (_options.UseProtocolA)
                    {
                        if (response.Count >= 2 &&
                            response[response.Count - 2] == 0x0D &&
                            response[response.Count - 1] == 0x0A)
                        {
                            return Encoding.ASCII.GetString(response.ToArray()).Trim();
                        }
                    }
                    else
                    {
                        if (buffer[i] == 0x03)
                        {
                            var result = Encoding.ASCII.GetString(response.ToArray());
                            if (result.StartsWith("\x02") && result.EndsWith("\x03"))
                            {
                                result = result.Substring(1, result.Length - 2);
                            }
                            return result.Trim();
                        }
                    }
                }
            }
            await Task.Delay(10);
        }

        return Encoding.ASCII.GetString(response.ToArray()).Trim();
    }

    #endregion

    public void Dispose()
    {
        _pollingService?.Dispose();
        if (!UseSharedConnection)
        {
            _networkStream?.Dispose();
            _tcpClient?.Dispose();
        }
        _ioLock.Dispose();
        foreach (var sem in _axisMovelocks.Values)
            sem.Dispose();
        GC.SuppressFinalize(this);
    }
}
