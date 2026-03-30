using System;
using System.IO;
using System.Text.Json;

namespace IndustrialAutomation.Application.Models;

/// <summary>
/// 視覺校正參數（4 點校正：0°、45°、90°、-45°(=135°)）
/// 用於像素座標 → 手臂座標 mm 轉換
/// 使用 4 點分段線性插值，角度正規化到 [0, 180)
/// </summary>
public class VisionCalibrationConfig
{
    /// <summary>0° 基準像素 X（校正時記錄）</summary>
    public double RefPixelX { get; set; }

    /// <summary>0° 基準像素 Y（校正時記錄）</summary>
    public double RefPixelY { get; set; }

    /// <summary>0° 基準角度（校正時記錄）</summary>
    public double RefAngle { get; set; }

    /// <summary>90° 像素 X（校正時記錄）</summary>
    public double Pixel90X { get; set; }

    /// <summary>90° 像素 Y（校正時記錄）</summary>
    public double Pixel90Y { get; set; }

    /// <summary>90° 角度（校正時記錄）</summary>
    public double Pixel90Angle { get; set; }

    /// <summary>X 軸 mm/pixel（保留相容性）</summary>
    public double MmPerPixelX { get; set; }

    /// <summary>Y 軸 mm/pixel（保留相容性）</summary>
    public double MmPerPixelY { get; set; }

    /// <summary>角度比例：手臂度/像素度（自動計算）</summary>
    public double AngleScale { get; set; }

    /// <summary>是否已完成校正</summary>
    public bool IsCalibrated { get; set; }

    // ==================== 4 點校正實測資料 ====================
    // GetCG0  (P23): X=-360.801, Y=282.505, U=-90.527, J6F=1  (視覺 0°)
    // GetCG45 (P25): X=-360.719, Y=277.005, U=-44.44,  J6F=1  (視覺 45°)
    // GetCG90 (P24): X=-357.302, Y=273.504, U=-0.935,  J6F=0  (視覺 90°)
    // GetCG_45(P26): X=-353.302, Y=272.504, U=36.889,  J6F=0  (視覺 -45°=135°)

    // 相對 GetCG0 的偏移量（從實際教點取得，全部正方向）
    private const double CG45_DX = 0.082;    // GetCG45.X - GetCG0.X
    private const double CG45_DY = -5.500;   // GetCG45.Y - GetCG0.Y
    private const double CG45_DU = 46.087;   // GetCG45.U - GetCG0.U

    private const double CG90_DX = 3.499;    // GetCG90.X - GetCG0.X
    private const double CG90_DY = -9.001;   // GetCG90.Y - GetCG0.Y
    private const double CG90_DU = 89.592;   // GetCG90.U - GetCG0.U

    private const double CGN45_DX = 7.499;   // GetCG_45.X - GetCG0.X
    private const double CGN45_DY = -10.001; // GetCG_45.Y - GetCG0.Y
    private const double CGN45_DU = 127.416; // GetCG_45.U - GetCG0.U

    // 偏心參數（用於接近 180° 的小負角度圓弧補償）
    private const double ECC_R = 6.861;         // 偏心半徑 mm
    private const double ECC_PHI_DEG = 246.97;   // 偏心角度 degrees
    private const double REF_ROBOT_U = -90.527;  // GetCG0 的 U 軸角度

    /// <summary>
    /// 從 0° 和 90° 校正資料計算角度比例
    /// </summary>
    public bool CalculateScale()
    {
        double dpx = Pixel90X - RefPixelX;
        double dpy = Pixel90Y - RefPixelY;
        double dpa = Pixel90Angle - RefAngle;

        // 角度差正規化（處理 0°/360° 跨越）
        while (dpa > 180) dpa -= 360;
        while (dpa < -180) dpa += 360;

        // 像素差和角度差都太小代表校正資料有誤
        if (Math.Abs(dpx) < 5 && Math.Abs(dpy) < 5 && Math.Abs(dpa) < 5)
            return false;

        // 角度比例 = 手臂角度差 / 像素角度差
        if (Math.Abs(dpa) > 1)
            AngleScale = CG90_DU / dpa;

        IsCalibrated = true;
        return true;
    }

    /// <summary>
    /// 像素座標 → 手臂座標 mm 補償值
    /// 角度正規化到 [0, 180)，讓所有角度走正方向 dU
    /// XY 補償使用 4 點分段線性插值（GetCG0→GetCG45→GetCG90→GetCG_45）
    /// 接近 180° 的角度 wrap 成小負 dU，用偏心公式
    /// </summary>
    public (double dX, double dY, double dU) ConvertToRobot(double pixelX, double pixelY, double angle)
    {
        // 1. 角度差正規化到 [-180, 180]（處理 0°/360° 跨越）
        double angleDiff = angle - RefAngle;
        while (angleDiff > 180) angleDiff -= 360;
        while (angleDiff < -180) angleDiff += 360;

        // 2. 180° 物件對稱：正規化到 [0, 180)
        //    讓 -45° → 135°，機器人走正方向過 GetCG90 到 GetCG_45
        while (angleDiff >= 180) angleDiff -= 180;
        while (angleDiff < 0) angleDiff += 180;

        // 3. 接近 180° 的角度（>150°）wrap 成小負值
        //    例如 175° → -5°，機器人從 GetCG0 微退即可
        if (angleDiff > 150)
            angleDiff -= 180;

        double dU = angleDiff * AngleScale;

        // 4. XY 補償
        double dX, dY;

        if (dU >= 0)
        {
            // 正角度：4 點分段線性插值（全部有實測資料）
            if (dU <= CG45_DU)
            {
                // 0° → 45° 段
                double t = dU / CG45_DU;
                dX = t * CG45_DX;
                dY = t * CG45_DY;
            }
            else if (dU <= CG90_DU)
            {
                // 45° → 90° 段
                double t = (dU - CG45_DU) / (CG90_DU - CG45_DU);
                dX = CG45_DX + t * (CG90_DX - CG45_DX);
                dY = CG45_DY + t * (CG90_DY - CG45_DY);
            }
            else if (dU <= CGN45_DU)
            {
                // 90° → 135°(-45°) 段
                double t = (dU - CG90_DU) / (CGN45_DU - CG90_DU);
                dX = CG90_DX + t * (CGN45_DX - CG90_DX);
                dY = CG90_DY + t * (CGN45_DY - CG90_DY);
            }
            else
            {
                // 超過 135°：鉗位在 GetCG_45
                dX = CGN45_DX;
                dY = CGN45_DY;
            }
        }
        else
        {
            // 小負角度（接近 180°=0° 的 wrap）：偏心圓弧公式
            double refRad = (REF_ROBOT_U + ECC_PHI_DEG) * Math.PI / 180.0;
            double targetRad = (REF_ROBOT_U + dU + ECC_PHI_DEG) * Math.PI / 180.0;
            dX = ECC_R * (Math.Cos(targetRad) - Math.Cos(refRad));
            dY = ECC_R * (Math.Sin(targetRad) - Math.Sin(refRad));
        }

        return (dX, dY, dU);
    }

    /// <summary>存檔</summary>
    public void SaveToFile(string path)
    {
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }

    /// <summary>讀檔</summary>
    public static VisionCalibrationConfig? LoadFromFile(string path)
    {
        if (!File.Exists(path))
            return null;

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<VisionCalibrationConfig>(json);
    }
}
