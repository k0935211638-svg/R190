using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Robot control contract. Implemented by Epson-RC70-Pack, FANUC-Robot-Pack, etc.
    /// </summary>
    public interface IRobotController : IDeviceConnection
    {
        Task<Result> MotorOnAsync(CancellationToken ct = default);
        Task<Result> MotorOffAsync(CancellationToken ct = default);
        Task<Result> HomeAsync(CancellationToken ct = default);
        Task<Result> JogAsync(string axis, double distance, CancellationToken ct = default);
        Task<Result> SetSpeedAsync(int speedPercent, CancellationToken ct = default);
        Task<Result> MoveToPositionAsync(Position target, CancellationToken ct = default);
        Task<Result<Position>> GetCurrentPositionAsync(CancellationToken ct = default);
        Task<Result<string>> ExecuteCommandAsync(string command, CancellationToken ct = default);
    }
}
