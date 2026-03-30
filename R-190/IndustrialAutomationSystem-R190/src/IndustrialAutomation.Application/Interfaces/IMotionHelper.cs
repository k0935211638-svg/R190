using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;

namespace IndustrialAutomation.Application.Interfaces;

public interface IMotionHelper
{
    Task<ActionResult> ExecuteStepAsync(WorkflowStep step);
    Task<ActionResult> MoveAsync(Position position);
    Task<ActionResult> PickAsync(Position position);
    Task<ActionResult> PlaceAsync(Position position);
    Task<ActionResult> WaitAsync(int milliseconds);
    Task<ActionResult> SetPLCOutputAsync(int address, bool value);
    Task<ActionResult<bool>> ReadPLCInputAsync(int address);
    Task<ActionResult<string>> ReadRFIDAsync(int port);
    Task<ActionResult> WriteRFIDAsync(int port, string data);
    Task<ActionResult<bool>> CheckSensorAsync(int port);
    Task<ActionResult> InitializeDevicesAsync();
    Task<ActionResult> DisconnectAllDevicesAsync();
}