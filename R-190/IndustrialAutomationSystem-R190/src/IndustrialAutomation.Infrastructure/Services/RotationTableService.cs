using System;
using System.Threading;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.Logging;
using ToroTech.DevicePack.KeyenceMotion;

namespace IndustrialAutomation.Infrastructure.Services;

/// <summary>
/// 旋轉台服務 — 封裝 KeyenceMotionController 的單軸操作
/// 旋轉台固定使用第 1 軸（axisNumber = 1）
/// </summary>
public class RotationTableService : IRotationTableService, IDisposable
{
    private readonly ILogger<RotationTableService> _logger;
    private readonly KeyenceMotionController _motionController;
    private const int AXIS_NUMBER = 1;

    private bool _isServoOn;
    private double _currentPosition;
    private bool _isMoving;
    private bool _hasError;
    private bool _disposed;

    public bool IsServoOn => _isServoOn;
    public double CurrentPosition => _currentPosition;
    public bool IsMoving => _isMoving;
    public bool HasError => _hasError;

    public event Action<double>? PositionChanged;
    public event Action<bool>? ServoStateChanged;
    public event Action? MoveCompleted;

    public RotationTableService(
        ILogger<RotationTableService> logger,
        KeyenceMotionController motionController)
    {
        _logger = logger;
        _motionController = motionController;

        // 訂閱軸位置變化事件
        _motionController.AxisPositionChanged += OnAxisPositionChanged;
    }

    private void OnAxisPositionChanged(object? sender, AxisPositionChangedEventArgs e)
    {
        if (e.AxisNumber != AXIS_NUMBER) return;

        _currentPosition = e.Position;
        PositionChanged?.Invoke(e.Position);
    }

    public async Task<bool> ServoOnAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("旋轉台 Servo ON");
            var result = await _motionController.ServoOnAsync(AXIS_NUMBER, ct);

            if (result.IsSuccess)
            {
                _isServoOn = true;
                ServoStateChanged?.Invoke(true);
                _logger.LogInformation("旋轉台 Servo ON 成功");
                return true;
            }

            _logger.LogError("旋轉台 Servo ON 失敗: {Error}", result.Error);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "旋轉台 Servo ON 異常");
            return false;
        }
    }

    public async Task<bool> ServoOffAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("旋轉台 Servo OFF");
            var result = await _motionController.ServoOffAsync(AXIS_NUMBER, ct);

            if (result.IsSuccess)
            {
                _isServoOn = false;
                ServoStateChanged?.Invoke(false);
                _logger.LogInformation("旋轉台 Servo OFF 成功");
                return true;
            }

            _logger.LogError("旋轉台 Servo OFF 失敗: {Error}", result.Error);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "旋轉台 Servo OFF 異常");
            return false;
        }
    }

    public async Task<bool> HomeAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("旋轉台開始原點復歸");
            _isMoving = true;

            var result = await _motionController.HomeAsync(AXIS_NUMBER, ct);

            if (result.IsSuccess)
            {
                _logger.LogInformation("旋轉台原點復歸指令發送成功");
                return true;
            }

            _isMoving = false;
            _logger.LogError("旋轉台原點復歸失敗: {Error}", result.Error);
            return false;
        }
        catch (Exception ex)
        {
            _isMoving = false;
            _logger.LogError(ex, "旋轉台原點復歸異常");
            return false;
        }
    }

    public async Task<bool> MoveToPositionAsync(double position, double speed, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("旋轉台移動到 {Position}, 速度 {Speed}", position, speed);
            _isMoving = true;

            var result = await _motionController.MoveAbsoluteAsync(AXIS_NUMBER, position, speed, ct);

            if (result.IsSuccess)
            {
                _logger.LogInformation("旋轉台移動指令發送成功");
                return true;
            }

            _isMoving = false;
            _logger.LogError("旋轉台移動失敗: {Error}", result.Error);
            return false;
        }
        catch (Exception ex)
        {
            _isMoving = false;
            _logger.LogError(ex, "旋轉台移動異常");
            return false;
        }
    }

    public async Task<bool> WaitMoveCompleteAsync(double targetPosition, int timeoutMs = 30000, CancellationToken ct = default)
    {
        try
        {
            var completed = await _motionController.WaitMoveCompleteAsync(AXIS_NUMBER, targetPosition, timeoutMs, ct);

            _isMoving = false;

            if (completed)
            {
                _logger.LogInformation("旋轉台移動完成，到位: {Position}", targetPosition);
                MoveCompleted?.Invoke();
                return true;
            }

            _logger.LogWarning("旋轉台移動超時，目標: {Position}", targetPosition);
            return false;
        }
        catch (Exception ex)
        {
            _isMoving = false;
            _logger.LogError(ex, "旋轉台等待移動完成異常");
            return false;
        }
    }

    public async Task<bool> JogAsync(double distance, double speed = 0, CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("旋轉台 JOG 移動: {Distance}, 速度: {Speed}", distance, speed);
            _isMoving = true;

            var result = await _motionController.JogAsync(AXIS_NUMBER, distance, speed, ct);

            if (result.IsSuccess)
            {
                return true;
            }

            _isMoving = false;
            _logger.LogError("旋轉台 JOG 失敗: {Error}", result.Error);
            return false;
        }
        catch (Exception ex)
        {
            _isMoving = false;
            _logger.LogError(ex, "旋轉台 JOG 異常");
            return false;
        }
    }

    public async Task<bool> StopAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("旋轉台停止");

            var result = await _motionController.StopAsync(AXIS_NUMBER, ct);
            _isMoving = false;

            if (result.IsSuccess)
            {
                _logger.LogInformation("旋轉台已停止");
                return true;
            }

            _logger.LogError("旋轉台停止失敗: {Error}", result.Error);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "旋轉台停止異常");
            return false;
        }
    }

    public async Task<double> GetPositionAsync(CancellationToken ct = default)
    {
        try
        {
            var result = await _motionController.GetAxisPositionAsync(AXIS_NUMBER, ct);

            if (result.IsSuccess)
            {
                _currentPosition = result.Value;
                return result.Value;
            }

            _logger.LogWarning("讀取旋轉台位置失敗: {Error}", result.Error);
            return _currentPosition;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "讀取旋轉台位置異常");
            return _currentPosition;
        }
    }

    public async Task<bool> ClearErrorAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("清除旋轉台錯誤");

            var result = await _motionController.ClearAxisErrorAsync(AXIS_NUMBER, ct);

            if (result.IsSuccess)
            {
                _hasError = false;
                _logger.LogInformation("旋轉台錯誤已清除");
                return true;
            }

            _logger.LogError("清除旋轉台錯誤失敗: {Error}", result.Error);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "清除旋轉台錯誤異常");
            return false;
        }
    }

    public void StartPolling()
    {
        _motionController.PollingService?.StartPolling();
        _logger.LogInformation("旋轉台即時輪詢已啟動");
    }

    public async Task StopPollingAsync()
    {
        if (_motionController.PollingService != null)
        {
            await _motionController.PollingService.StopPollingAsync();
        }
        _logger.LogInformation("旋轉台即時輪詢已停止");
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _motionController.AxisPositionChanged -= OnAxisPositionChanged;
            _disposed = true;
        }
    }
}
