using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// PLC control contract. Implemented by Modbus-TCP, Omron-PLC, Keyence-PLC packs.
    /// </summary>
    public interface IPlcController : IDeviceConnection
    {
        Task<Result<bool>> ReadDIAsync(int address, CancellationToken ct = default);
        Task<Result> WriteDOAsync(int address, bool value, CancellationToken ct = default);
        Task<Result<int>> ReadRegisterAsync(int address, CancellationToken ct = default);
        Task<Result> WriteRegisterAsync(int address, int value, CancellationToken ct = default);
        Task<Result<bool[]>> ReadDIRangeAsync(int startAddress, int count, CancellationToken ct = default);
        Task<Result> WriteDORangeAsync(int startAddress, bool[] values, CancellationToken ct = default);
    }
}
