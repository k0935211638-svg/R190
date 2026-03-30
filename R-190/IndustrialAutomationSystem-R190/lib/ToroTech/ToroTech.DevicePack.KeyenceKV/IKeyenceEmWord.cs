using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.DevicePack.KeyenceKV
{
    /// <summary>
    /// Keyence brand-specific extension: EM area word read/write.
    /// Used for four-axis (松下/TOYO) control via EM registers.
    /// </summary>
    public interface IKeyenceEmWord
    {
        Task<Result<int>> ReadEmWordAsync(string emAddress, CancellationToken ct = default);
        Task<Result> WriteEmWordAsync(string emAddress, ushort value, CancellationToken ct = default);
    }
}
