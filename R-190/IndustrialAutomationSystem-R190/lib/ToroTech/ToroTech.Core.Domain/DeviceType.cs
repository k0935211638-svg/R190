namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Device category enumeration. Extensible for project-specific types.
    /// </summary>
    public enum DeviceType
    {
        Unknown = 0,
        Robot,
        PLC,
        IOModule,
        Scanner,
        Camera,
        Light,
        MotionController,
        Actuator,
        Sensor,
        AI,
        Welder,
        Custom = 100
    }
}
