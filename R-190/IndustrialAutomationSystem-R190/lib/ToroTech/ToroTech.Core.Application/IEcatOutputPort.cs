using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// EtherCAT digital output abstraction. Used by TOYO-TC100-Pack (depends on this interface,
    /// not directly on Advantech-Motion-Pack). Implemented by Advantech-Motion-Pack.
    /// </summary>
    public interface IEcatOutputPort
    {
        Task<Result> WriteDoWordAsync(int slaveId, int offset, ushort value, CancellationToken ct = default);
        Task<Result<ushort>> ReadDiWordAsync(int slaveId, int offset, CancellationToken ct = default);
    }
}
