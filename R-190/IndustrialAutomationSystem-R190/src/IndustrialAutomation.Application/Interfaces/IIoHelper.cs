using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;

namespace IndustrialAutomation.Application.Interfaces;

public interface IIoHelper
{
    Task<ActionResult> ConnectAsync();
    Task<ActionResult> DisconnectAsync();
    Task<ActionResult<string>> ReadRFIDAsync(int port);
    Task<ActionResult> WriteRFIDAsync(int port, string data);
    Task<ActionResult<bool>> ReadSensorAsync(int port);
    Task<ActionResult> SetOutputAsync(int port, bool value);
    Task<DeviceStatus> GetStatusAsync();
    bool IsConnected { get; }
}