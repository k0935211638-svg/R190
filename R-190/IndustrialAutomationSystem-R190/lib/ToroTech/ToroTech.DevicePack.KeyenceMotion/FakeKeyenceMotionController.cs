using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ToroTech.Core.Application;
using ToroTech.Core.Domain;

namespace ToroTech.DevicePack.KeyenceMotion;

/// <summary>
/// Fake Keyence Motion 控制器 - 用於測試和開發
/// 模擬 N 軸控制系統行為
/// </summary>
public class FakeKeyenceMotionController : IMotionController, IDisposable
{
    private readonly ILogger<FakeKeyenceMotionController> _logger;
    private readonly KeyenceMotionOptions _options;

    private bool _isConnected;
    private readonly Dictionary<int, double> _axisPositions = new();
    private readonly Dictionary<int, bool> _servoStates = new();
    private readonly Dictionary<int, bool> _axisMoving = new();
    private readonly Dictionary<int, AxisParameter> _axisParameters = new();

    public string DeviceName => "FakeKeyenceMotionController";
    public DeviceType DeviceType => DeviceType.MotionController;
    public bool IsConnected => _isConnected;
    public int AxisCount => _options.AxisCount;
    public IPlcPollingService? PollingService => null;

    public event EventHandler<AxisStatusChangedEventArgs>? AxisStatusChanged;
    public event EventHandler<AxisPositionChangedEventArgs>? AxisPositionChanged;
    public event EventHandler<DeviceConnectionEventArgs>? ConnectionStateChanged;

    public FakeKeyenceMotionController(
        ILogger<FakeKeyenceMotionController> logger,
        IOptions<KeyenceMotionOptions> options)
    {
        _logger = logger;
        _options = options.Value;

        // 初始化軸狀態
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            _axisPositions[i] = 0;
            _servoStates[i] = false;
            _axisMoving[i] = false;
            _axisParameters[i] = new AxisParameter
            {
                AxisNumber = i,
                AccelerationTime = 1000,
                DecelerationTime = 1000
            };
        }
    }

    #region 連線管理

    public Task<Result<bool>> ConnectAsync(CancellationToken cancellationToken = default)
    {
        _isConnected = true;
        _logger.LogInformation("[Fake] 已連接到模擬 PLC");

        ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(
            DeviceName, DeviceType, true));

        return Task.FromResult(Result.Success(true));
    }

    public Task DisconnectAsync()
    {
        _isConnected = false;
        _logger.LogInformation("[Fake] 已中斷模擬 PLC 連接");

        ConnectionStateChanged?.Invoke(this, new DeviceConnectionEventArgs(
            DeviceName, DeviceType, false));

        return Task.CompletedTask;
    }

    #endregion

    #region Servo 控制

    public async Task<Result> ServoOnAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        await Task.Delay(100, ct);
        _servoStates[axisNumber] = true;
        _logger.LogInformation("[Fake] 軸{Axis} Servo ON", axisNumber);

        return Result.Success();
    }

    public async Task<Result> ServoOffAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        await Task.Delay(50, ct);
        _servoStates[axisNumber] = false;
        _logger.LogInformation("[Fake] 軸{Axis} Servo OFF", axisNumber);

        return Result.Success();
    }

    public async Task<Result> AllServoOnAsync(CancellationToken ct = default)
    {
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            await ServoOnAsync(i, ct);
        }
        return Result.Success();
    }

    public async Task<Result> AllServoOffAsync(CancellationToken ct = default)
    {
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            await ServoOffAsync(i, ct);
        }
        return Result.Success();
    }

    #endregion

    #region 運動控制

    public async Task<Result> JogAsync(int axisNumber, double distance, double speed = 0, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        _axisMoving[axisNumber] = true;
        _logger.LogInformation("[Fake] 軸{Axis} JOG 移動 {Distance:F2}mm", axisNumber, distance);

        // 模擬移動過程
        double targetPosition = _axisPositions[axisNumber] + distance;
        int steps = 10;
        double increment = distance / steps;

        for (int i = 0; i < steps && !ct.IsCancellationRequested; i++)
        {
            await Task.Delay(50, ct);
            _axisPositions[axisNumber] += increment;

            AxisPositionChanged?.Invoke(this, new AxisPositionChangedEventArgs
            {
                AxisNumber = axisNumber,
                Position = _axisPositions[axisNumber]
            });
        }

        _axisPositions[axisNumber] = targetPosition;
        _axisMoving[axisNumber] = false;

        return Result.Success();
    }

    public async Task<Result> MoveAbsoluteAsync(int axisNumber, double position, double speed, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        _axisMoving[axisNumber] = true;
        _logger.LogInformation("[Fake] 軸{Axis} 絕對移動到 {Position:F2}mm, 速度 {Speed:F0}mm/min",
            axisNumber, position, speed);

        // 模擬移動指令發送
        await Task.Delay(20, ct);

        // 啟動背景移動任務
        _ = SimulateMoveAsync(axisNumber, position, speed, ct);

        return Result.Success();
    }

    private async Task SimulateMoveAsync(int axisNumber, double targetPosition, double speed, CancellationToken ct)
    {
        double currentPosition = _axisPositions[axisNumber];
        double distance = targetPosition - currentPosition;
        double direction = Math.Sign(distance);

        // 計算移動時間 (speed 是 mm/min)
        double durationSeconds = Math.Abs(distance) / (speed / 60.0);
        int steps = Math.Max(10, (int)(durationSeconds * 20)); // 至少 10 步，每秒 20 更新
        double increment = distance / steps;
        int delayMs = Math.Max(50, (int)(durationSeconds * 1000 / steps));

        for (int i = 0; i < steps && !ct.IsCancellationRequested; i++)
        {
            await Task.Delay(delayMs, ct);
            _axisPositions[axisNumber] += increment;

            AxisPositionChanged?.Invoke(this, new AxisPositionChangedEventArgs
            {
                AxisNumber = axisNumber,
                Position = _axisPositions[axisNumber]
            });
        }

        _axisPositions[axisNumber] = targetPosition;
        _axisMoving[axisNumber] = false;
    }

    public async Task<bool> WaitMoveCompleteAsync(int axisNumber, double targetPosition, int timeoutMs = 30000, CancellationToken ct = default)
    {
        var startTime = DateTime.Now;

        while (!ct.IsCancellationRequested)
        {
            double currentPosition = _axisPositions[axisNumber];
            bool positionReached = Math.Abs(currentPosition - targetPosition) <= 0.5;
            bool notMoving = !_axisMoving[axisNumber];

            if (positionReached && notMoving)
            {
                _logger.LogInformation("[Fake] 軸{Axis} 移動完成 - 位置: {Pos:F2}mm", axisNumber, currentPosition);
                return true;
            }

            if ((DateTime.Now - startTime).TotalMilliseconds >= timeoutMs)
            {
                _logger.LogWarning("[Fake] 軸{Axis} 移動超時", axisNumber);
                return false;
            }

            await Task.Delay(50, ct);
        }

        return false;
    }

    public async Task<Result> HomeAsync(int axisNumber, CancellationToken ct = default)
    {
        return await HomeAsync(axisNumber, 1, ct);
    }

    public async Task<Result> HomeAsync(int axisNumber, int homeMode, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Result.Failure("無效的軸號");

        _logger.LogInformation("[Fake] 軸{Axis} 原點復歸 (模式: {Mode})", axisNumber, homeMode);

        _axisMoving[axisNumber] = true;

        // 模擬原點復歸過程
        await Task.Delay(1000, ct);

        _axisPositions[axisNumber] = 0;
        _axisMoving[axisNumber] = false;

        AxisPositionChanged?.Invoke(this, new AxisPositionChangedEventArgs
        {
            AxisNumber = axisNumber,
            Position = 0
        });

        _logger.LogInformation("[Fake] 軸{Axis} 原點復歸完成", axisNumber);
        return Result.Success();
    }

    public Task<Result> StopAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Task.FromResult(Result.Failure("無效的軸號"));

        _axisMoving[axisNumber] = false;
        _logger.LogInformation("[Fake] 軸{Axis} 已停止", axisNumber);

        return Task.FromResult(Result.Success());
    }

    public async Task<Result> StopAllAsync(CancellationToken ct = default)
    {
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            _axisMoving[i] = false;
        }
        _logger.LogInformation("[Fake] 全部軸已停止");

        return Result.Success();
    }

    public Task<Result> ResetPositionAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Task.FromResult(Result.Failure("無效的軸號"));

        _axisPositions[axisNumber] = 0;
        _logger.LogInformation("[Fake] 軸{Axis} 數值已清零", axisNumber);

        return Task.FromResult(Result.Success());
    }

    #endregion

    #region 多軸同步移動

    public async Task<Result> MoveMultipleAxesSyncAsync(params (int axisNumber, double position, double speed)[] moves)
    {
        if (moves == null || moves.Length == 0)
            return Result.Failure("沒有指定要移動的軸");

        _logger.LogInformation("[Fake] 多軸同步移動: {Axes}",
            string.Join(", ", moves.Select(m => $"軸{m.axisNumber}→{m.position:F2}mm")));

        foreach (var (axisNumber, position, speed) in moves)
        {
            await MoveAbsoluteAsync(axisNumber, position, speed);
        }

        return Result.Success();
    }

    public async Task<bool> WaitMultipleMoveCompleteAsync(int timeoutMs, params (int axisNumber, double targetPosition)[] waits)
    {
        if (waits == null || waits.Length == 0)
            return true;

        var tasks = waits.Select(w =>
            WaitMoveCompleteAsync(w.axisNumber, w.targetPosition, timeoutMs)
        ).ToArray();

        var results = await Task.WhenAll(tasks);
        return results.All(r => r);
    }

    #endregion

    #region 點位移動

    public async Task<Result> MoveToPositionAsync(double[] positions, double speed, CancellationToken ct = default)
    {
        if (positions == null || positions.Length != _options.AxisCount)
            return Result.Failure($"位置數量不符合軸數 ({_options.AxisCount})");

        var moves = positions
            .Select((pos, idx) => (axisNumber: idx + 1, position: pos, speed))
            .ToArray();

        return await MoveMultipleAxesSyncAsync(moves);
    }

    #endregion

    #region 狀態讀取

    public Task<Result<double>> GetAxisPositionAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Task.FromResult(Result.Failure<double>("無效的軸號"));

        return Task.FromResult(Result.Success(_axisPositions[axisNumber]));
    }

    public Task<Result<AxisStatus>> GetAxisStatusAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Task.FromResult(Result.Failure<AxisStatus>("無效的軸號"));

        var status = new AxisStatus
        {
            AxisNumber = axisNumber,
            AxisName = GetAxisName(axisNumber),
            PulsePerMm = _options.PulsePerMm,
            CurCrd = (int)(_axisPositions[axisNumber] * _options.PulsePerMm)
        };

        // 模擬狀態位元
        if (_servoStates[axisNumber])
        {
            status.ParseStatusWord(0x2800); // XSvOn + XSvRdy
        }

        if (_axisMoving[axisNumber])
        {
            status.ParseStatusWord((ushort)(status.XSvOn ? 0x2808 : 0x0008)); // + XAxisBusy
        }

        return Task.FromResult(Result.Success(status));
    }

    public async Task<Result<Dictionary<int, double>>> GetAllPositionsAsync(CancellationToken ct = default)
    {
        return Result.Success(new Dictionary<int, double>(_axisPositions));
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

    public Task<Result> SetAxisParameterAsync(int axisNumber, AxisParameter parameter, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Task.FromResult(Result.Failure("無效的軸號"));

        _axisParameters[axisNumber] = parameter;
        _logger.LogInformation("[Fake] 軸{Axis} 參數已設定", axisNumber);

        return Task.FromResult(Result.Success());
    }

    public async Task<Result> InitializeAxisParametersAsync(List<AxisParameter> parameters, CancellationToken ct = default)
    {
        foreach (var param in parameters)
        {
            await SetAxisParameterAsync(param.AxisNumber, param, ct);
        }
        return Result.Success();
    }

    #endregion

    #region 錯誤處理

    public Task<Result> ClearAxisErrorAsync(int axisNumber, CancellationToken ct = default)
    {
        if (!ValidateAxisNumber(axisNumber))
            return Task.FromResult(Result.Failure("無效的軸號"));

        _logger.LogInformation("[Fake] 軸{Axis} 錯誤已清除", axisNumber);
        return Task.FromResult(Result.Success());
    }

    public async Task<Result> ClearAllErrorsAsync(CancellationToken ct = default)
    {
        for (int i = 1; i <= _options.AxisCount; i++)
        {
            await ClearAxisErrorAsync(i, ct);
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

    #endregion

    public void Dispose()
    {
        _isConnected = false;
        GC.SuppressFinalize(this);
    }
}
