namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Workflow execution state.
    /// </summary>
    public enum WorkflowStatus
    {
        Ready = 0,
        Running,
        Paused,
        Completed,
        Error,
        Stopped
    }
}
