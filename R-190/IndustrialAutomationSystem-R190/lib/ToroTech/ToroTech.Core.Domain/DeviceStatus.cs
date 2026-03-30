namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Device connection/runtime state.
    /// </summary>
    public enum DeviceStatus
    {
        Unknown = 0,
        Connected,
        Disconnected,
        Error
    }
}
