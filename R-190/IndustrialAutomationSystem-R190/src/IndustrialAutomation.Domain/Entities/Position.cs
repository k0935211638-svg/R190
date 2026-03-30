namespace IndustrialAutomation.Domain.Entities;

public class Position
{
    /// <summary>
    /// RC70 點位編號 (P0, P1, P2...)
    /// </summary>
    public int PointNumber { get; set; }

    public string Name { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
    public double Z { get; set; }
    public double RX { get; set; }
    public double RY { get; set; }
    public double RZ { get; set; }
    public double U { get; set; }
    public double V { get; set; }
    public double W { get; set; }
    public PositionType Type { get; set; }
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// 點位是否已定義 (RC70 nUndefined = 0 表示已定義)
    /// </summary>
    public bool IsDefined { get; set; } = true;

    /// <summary>
    /// 手臂姿態 (EPSON: 1=Righty, 2=Lefty)
    /// </summary>
    public int Hand { get; set; } = 1;

    /// <summary>
    /// 肘部姿態 (EPSON 六軸: 1=Above, 2=Below)
    /// </summary>
    public string Elbow { get; set; } = "";

    /// <summary>
    /// 腕部姿態 (EPSON 六軸: 1=NoFlip, 2=Flip)
    /// </summary>
    public string Wrist { get; set; } = "";
}

public enum PositionType
{
    PickPosition,
    PlacePosition,
    SafePosition,
    HomePosition,
    CustomPosition,
    ManualPosition,
    PresetPosition,
    CurrentPosition
}