using ToroTech.Core.Application;
using ToroTech.Core.Domain;

namespace ToroTech.DevicePack.KeyenceKV
{
    public class KeyenceKvOptions : DeviceOptionsBase
    {
        public override string DeviceName { get; set; } = "KeyenceKV";
        public override DeviceType DeviceType { get; set; } = DeviceType.PLC;

        public string IpAddress { get; set; } = "192.168.0.101";
        public int Port { get; set; } = 8501;
        public int ConnectionTimeoutMs { get; set; } = 3000;
        public int CommandTimeoutMs { get; set; } = 5000;
    }
}
