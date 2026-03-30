using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Base class for all device pack options. Each pack extends this with device-specific settings.
    /// </summary>
    public abstract class DeviceOptionsBase
    {
        /// <summary>
        /// Display name for the device. Override in derived class to set default.
        /// </summary>
        public virtual string DeviceName { get; set; } = string.Empty;

        /// <summary>
        /// Device category. Override in derived class to set default.
        /// </summary>
        public virtual DeviceType DeviceType { get; set; }

        /// <summary>
        /// When true, DI registers Fake implementation instead of Real. For development/testing.
        /// </summary>
        public bool UseFake { get; set; }
    }
}
