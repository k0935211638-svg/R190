using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Multi-device connection manager with auto-reconnect.
    /// </summary>
    public interface IConnectionManager
    {
        void RegisterDevice(string name, IDeviceConnection device);
        Task<Result> ConnectAllAsync(CancellationToken ct = default);
        Task DisconnectAllAsync();
        DeviceStatus GetDeviceStatus(string name);
        IReadOnlyList<string> GetRegisteredDeviceNames();
        bool AutoReconnectEnabled { get; set; }
        event EventHandler<DeviceConnectionEventArgs> DeviceStateChanged;
    }
}
