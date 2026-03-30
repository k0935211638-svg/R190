using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Light controller contract. Implemented by LTS-Light-Pack.
    /// </summary>
    public interface ILightPort : IDeviceConnection
    {
        Task<Result> SetBrightnessAsync(int channel, int value, CancellationToken ct = default);
        Task<Result> TurnOnAsync(int channel, CancellationToken ct = default);
        Task<Result> TurnOffAsync(int channel, CancellationToken ct = default);
    }
}
