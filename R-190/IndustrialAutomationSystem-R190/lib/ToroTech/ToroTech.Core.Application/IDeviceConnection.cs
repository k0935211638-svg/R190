using System;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Base connection contract for all devices. Every device pack implements this.
    /// </summary>
    public interface IDeviceConnection
    {
        string DeviceName { get; }
        DeviceType DeviceType { get; }
        bool IsConnected { get; }
        Task<Result<bool>> ConnectAsync(CancellationToken cancellationToken = default);
        Task DisconnectAsync();
        event EventHandler<DeviceConnectionEventArgs> ConnectionStateChanged;
    }

    public class DeviceConnectionEventArgs : EventArgs
    {
        public string DeviceName { get; }
        public DeviceType DeviceType { get; }
        public bool IsConnected { get; }
        public DateTime Timestamp { get; }

        public DeviceConnectionEventArgs(string deviceName, DeviceType deviceType, bool isConnected)
        {
            DeviceName = deviceName;
            DeviceType = deviceType;
            IsConnected = isConnected;
            Timestamp = DateTime.Now;
        }
    }
}
