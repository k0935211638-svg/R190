using System;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Scanner/RFID reader contract. Implemented by Balluff-RFID-Pack.
    /// </summary>
    public interface IScannerPort : IDeviceConnection
    {
        Task<Result<string>> ScanAsync(CancellationToken ct = default);
        Task<Result> StartContinuousScanAsync(CancellationToken ct = default);
        Task<Result> StopScanAsync();
        event EventHandler<ScanDataEventArgs> DataReceived;
    }

    public class ScanDataEventArgs : EventArgs
    {
        public string Data { get; }
        public DateTime Timestamp { get; }

        public ScanDataEventArgs(string data)
        {
            Data = data;
            Timestamp = DateTime.Now;
        }
    }
}
