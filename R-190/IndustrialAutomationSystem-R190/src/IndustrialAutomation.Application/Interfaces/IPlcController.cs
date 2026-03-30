using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;

namespace IndustrialAutomation.Application.Interfaces;

public interface IPlcController
{
    Task<ActionResult> ConnectAsync();
    Task<ActionResult> ConnectAsync(string ipAddress, int port);
    Task<ActionResult> DisconnectAsync();
    Task<ActionResult> WriteDOAsync(int address, bool value);
    Task<ActionResult<bool>> ReadDIAsync(int address);
    Task<ActionResult> WriteWordAsync(int address, int value);
    Task<ActionResult<int>> ReadWordAsync(int address);
    Task<ActionResult<int>> ReadEmWordAsync(string emAddress);
    Task<ActionResult> WriteEmWordAsync(string emAddress, ushort value);
    Task<DeviceStatus> GetStatusAsync();
    bool IsConnected { get; }
}