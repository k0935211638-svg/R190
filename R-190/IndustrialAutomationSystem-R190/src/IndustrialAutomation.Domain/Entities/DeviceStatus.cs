namespace IndustrialAutomation.Domain.Entities;

public class DeviceStatus
{
    public string DeviceName { get; set; } = string.Empty;
    public DeviceType DeviceType { get; set; }
    public bool IsConnected { get; set; }
    public bool IsReady { get; set; }
    public bool HasError { get; set; }
    public string ErrorMessage { get; set; } = string.Empty;
    public DateTime LastUpdateTime { get; set; }
    public Dictionary<string, object> Properties { get; set; } = new();
}

public enum DeviceType
{
    EpsonRobot,
    KeyencePLC,
    RFID,
    Sensor,
    MotionController,
    IOModule,
    BBU
}