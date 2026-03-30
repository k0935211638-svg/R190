using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// IO module control contract.
    /// </summary>
    public interface IIoController : IDeviceConnection
    {
        Task<Result<bool[]>> ReadDigitalInputsAsync(int startAddress, int count, CancellationToken ct = default);
        Task<Result> WriteDigitalOutputsAsync(int startAddress, bool[] values, CancellationToken ct = default);
        Task<Result<IReadOnlyList<IoChannel>>> GetAllChannelsAsync(CancellationToken ct = default);
    }
}
