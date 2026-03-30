using System;

namespace IndustrialAutomation.Application.Models;

/// <summary>
/// LabVIEW 視覺回傳結果（Eye-in-Hand 模式）
/// 回應格式: RobotVision,{dX},{dY},{dU},OK/NG,$
/// dX/dY/dU 為手臂座標系補償值，LabVIEW 已完成所有視覺計算
/// </summary>
public class VisionResult
{
    /// <summary>X 軸補償值（手臂座標系 mm）</summary>
    public double DeltaX { get; set; }

    /// <summary>Y 軸補償值（手臂座標系 mm）</summary>
    public double DeltaY { get; set; }

    /// <summary>U 軸補償值（角度 degree）</summary>
    public double DeltaU { get; set; }

    /// <summary>判定結果：true=OK（有料可取）, false=NG（無料）</summary>
    public bool Ok { get; set; }

    /// <summary>原始回應字串</summary>
    public string? RawResponse { get; set; }

    /// <summary>結果圖片路徑（LabVIEW 存檔於固定路徑）</summary>
    public string? ImagePath { get; set; }

    private const string COMMAND_PREFIX = "RobotVision";
    private const string DEFAULT_IMAGE_PATH = @"C:\Vision\Result.bmp";

    /// <summary>
    /// 解析 LabVIEW 回應字串
    /// 格式: RobotVision,{dX},{dY},{dU},OK/NG,$
    /// </summary>
    public static VisionResult? TryParse(string? response)
    {
        if (string.IsNullOrWhiteSpace(response))
            return null;

        var parts = response.Trim().Split(',');

        // 至少需要 6 個欄位: RobotVision,dX,dY,dU,OK/NG,$
        if (parts.Length < 6)
            return null;

        if (!parts[0].Trim().Equals(COMMAND_PREFIX, StringComparison.OrdinalIgnoreCase))
            return null;

        if (!double.TryParse(parts[1].Trim(), out double dx))
            return null;

        if (!double.TryParse(parts[2].Trim(), out double dy))
            return null;

        if (!double.TryParse(parts[3].Trim(), out double du))
            return null;

        bool ok = parts[4].Trim().Equals("OK", StringComparison.OrdinalIgnoreCase);

        return new VisionResult
        {
            DeltaX = dx,
            DeltaY = dy,
            DeltaU = du,
            Ok = ok,
            RawResponse = response,
            ImagePath = DEFAULT_IMAGE_PATH
        };
    }
}
