using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Application.Models;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Infrastructure.Services;

/// <summary>
/// 視覺服務實作（Eye-in-Hand 模式）
/// - LabVIEW 回傳像素座標 (pixelX, pixelY, angle)
/// - C# 透過 2 點校正（0° + 90°）將像素轉換為手臂 mm 補償值
/// </summary>
public class VisionService : IVisionService
{
    private readonly IVisionTcpClient _tcpClient;
    private readonly ILogger<VisionService> _logger;
    private VisionCalibrationConfig _calibration = new();

    private const string VISION_COMMAND = "RobotVision,$";
    private const int VISION_TIMEOUT_MS = 10000;

    private static readonly string DefaultCalibrationPath =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "calibration.json");

    public VisionService(IVisionTcpClient tcpClient, ILogger<VisionService> logger)
    {
        _tcpClient = tcpClient;
        _logger = logger;
    }

    public bool IsConnected => _tcpClient.IsConnected;
    public bool IsCalibrated => _calibration.IsCalibrated;

    public async Task<bool> ConnectAsync(string ip = "127.0.0.1", int port = 9999)
    {
        return await _tcpClient.ConnectAsync(ip, port);
    }

    public async Task DisconnectAsync()
    {
        await _tcpClient.DisconnectAsync();
    }

    public async Task<VisionResult?> QueryOnceAsync(CancellationToken ct = default)
    {
        try
        {
            if (!_tcpClient.IsConnected)
            {
                _logger.LogWarning("[Vision] LabVIEW 未連線");
                return null;
            }

            _logger.LogInformation("[Vision] 送出拍照指令: {Command}", VISION_COMMAND);

            var response = await _tcpClient.SendCommandAsync(VISION_COMMAND, VISION_TIMEOUT_MS);

            if (response == null)
            {
                _logger.LogWarning("[Vision] 未收到回應");
                return null;
            }

            var result = VisionResult.TryParse(response);

            if (result == null)
            {
                _logger.LogWarning("[Vision] 解析失敗: {Response}", response);
                return null;
            }

            if (result.Ok)
            {
                _logger.LogInformation("[Vision] OK — px={PX:F1}, py={PY:F1}, angle={Angle:F3}",
                    result.DeltaX, result.DeltaY, result.DeltaU);
            }
            else
            {
                _logger.LogInformation("[Vision] NG — 無料");
            }

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[Vision] 拍照查詢異常");
            return null;
        }
    }

    // ===================== 校正 =====================

    public async Task<VisionResult?> Calibrate0Async(CancellationToken ct = default)
    {
        var result = await QueryOnceAsync(ct);
        if (result == null || !result.Ok)
        {
            _logger.LogWarning("[Vision] 校正 0° 失敗：拍照無結果或 NG");
            return result;
        }

        _calibration.RefPixelX = result.DeltaX;
        _calibration.RefPixelY = result.DeltaY;
        _calibration.RefAngle = result.DeltaU;

        _logger.LogInformation("[Vision] 校正 0° 完成 — ref=({RefX:F1}, {RefY:F1}), refAngle={RefA:F3}",
            _calibration.RefPixelX, _calibration.RefPixelY, _calibration.RefAngle);

        return result;
    }

    public async Task<(bool Success, string Message)> Calibrate90Async(CancellationToken ct = default)
    {
        // 檢查是否已有 0° 基準
        if (_calibration.RefPixelX == 0 && _calibration.RefPixelY == 0)
            return (false, "請先完成 0° 校正");

        var result = await QueryOnceAsync(ct);
        if (result == null || !result.Ok)
            return (false, "拍照失敗或 NG");

        _calibration.Pixel90X = result.DeltaX;
        _calibration.Pixel90Y = result.DeltaY;
        _calibration.Pixel90Angle = result.DeltaU;

        if (!_calibration.CalculateScale())
            return (false, "像素差太小，校正失敗");

        // 存檔
        _calibration.SaveToFile(DefaultCalibrationPath);

        _logger.LogInformation(
            "[Vision] 校正完成 — mmPerPixelX={MmX:F6}, mmPerPixelY={MmY:F6}, angleScale={AS:F6}",
            _calibration.MmPerPixelX, _calibration.MmPerPixelY, _calibration.AngleScale);

        return (true, $"校正完成 mmPerPixel=({_calibration.MmPerPixelX:F6}, {_calibration.MmPerPixelY:F6}), angleScale={_calibration.AngleScale:F4}");
    }

    // ===================== 轉換 =====================

    public (double dX, double dY, double dU) ConvertToRobot(double pixelX, double pixelY, double angle)
    {
        if (!_calibration.IsCalibrated)
        {
            _logger.LogWarning("[Vision] 尚未校正，無法轉換");
            return (0, 0, 0);
        }

        var (dX, dY, dU) = _calibration.ConvertToRobot(pixelX, pixelY, angle);

        _logger.LogInformation(
            "[Vision] 轉換: pixel({PX:F1},{PY:F1}) → robot({DX:F3},{DY:F3}) mm, angle={DU:F3}°",
            pixelX, pixelY, dX, dY, dU);

        return (dX, dY, dU);
    }

    // ===================== 校正檔讀寫 =====================

    public bool LoadCalibration(string? path = null)
    {
        path ??= DefaultCalibrationPath;

        var config = VisionCalibrationConfig.LoadFromFile(path);
        if (config == null || !config.IsCalibrated)
        {
            _logger.LogInformation("[Vision] 無校正檔或未完成校正: {Path}", path);
            return false;
        }

        _calibration = config;
        _logger.LogInformation(
            "[Vision] 載入校正資料 — ref=({RefX:F1},{RefY:F1}), mmPerPixel=({MmX:F6},{MmY:F6})",
            _calibration.RefPixelX, _calibration.RefPixelY,
            _calibration.MmPerPixelX, _calibration.MmPerPixelY);

        return true;
    }
}
