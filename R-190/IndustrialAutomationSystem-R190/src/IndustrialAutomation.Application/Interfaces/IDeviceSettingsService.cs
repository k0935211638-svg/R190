using IndustrialAutomation.Domain.ValueObjects;

namespace IndustrialAutomation.Application.Interfaces;

public interface IDeviceSettingsService
{
    Task<DeviceConnectionSettings> GetEpsonRobotSettingsAsync();
    Task<DeviceConnectionSettings> GetKeyencePlcSettingsAsync();
    Task<SerialConnectionSettings> GetIoModuleSettingsAsync();
    Task<SerialConnectionSettings> GetBarcodeScannerSettingsAsync();

    Task<ActionResult> UpdateEpsonRobotSettingsAsync(DeviceConnectionSettings settings);
    Task<ActionResult> UpdateKeyencePlcSettingsAsync(DeviceConnectionSettings settings);
    Task<ActionResult> UpdateIoModuleSettingsAsync(SerialConnectionSettings settings);
    Task<ActionResult> UpdateBarcodeScannerSettingsAsync(SerialConnectionSettings settings);

    Task<ActionResult> SaveSettingsAsync();
    Task LoadSettingsAsync();
}

public class DeviceConnectionSettings
{
    public string IPAddress { get; set; } = string.Empty;
    public int Port { get; set; }
    public int ConnectionTimeout { get; set; }
}

public class SerialConnectionSettings
{
    public string ComPort { get; set; } = string.Empty;
    public int BaudRate { get; set; }
    public int Timeout { get; set; }
}