namespace IndustrialAutomation.Domain.Entities;

public class Workflow
{
    public string Name { get; set; } = string.Empty;
    public List<WorkflowStep> Steps { get; set; } = new();
    public bool IsEnabled { get; set; } = true;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime ModifiedAt { get; set; } = DateTime.Now;
    public WorkflowStatus Status { get; set; } = WorkflowStatus.Ready;
    
    public void AddStep(WorkflowStep step)
    {
        Steps.Add(step);
        ModifiedAt = DateTime.Now;
    }
    
    public void RemoveStep(int stepId)
    {
        Steps.RemoveAll(s => s.Id == stepId);
        ModifiedAt = DateTime.Now;
    }
}

public enum WorkflowStatus
{
    Ready,
    Running,
    Paused,
    Completed,
    Error,
    Stopped
}