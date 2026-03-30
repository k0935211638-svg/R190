using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Multi-axis motion controller contract. Implemented by Advantech-Motion-Pack.
    /// </summary>
    public interface IMotionController : IDeviceConnection
    {
        Task<Result> MoveAbsoluteAsync(Position target, CancellationToken ct = default);
        Task<Result> MoveRelativeAsync(Position offset, CancellationToken ct = default);
        Task<Result> HomeAsync(int axisIndex, CancellationToken ct = default);
        Task<Result> HomeAllAsync(CancellationToken ct = default);
        Task<Result> StopAsync(int axisIndex, CancellationToken ct = default);
        Task<Result> StopAllAsync(CancellationToken ct = default);
        Task<Result<Position>> GetPositionAsync(CancellationToken ct = default);
        int AxisCount { get; }
    }
}
