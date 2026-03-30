namespace IndustrialAutomation.Domain.Entities;

public class WorkflowStep
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public WorkflowActionType ActionType { get; set; }
    public Dictionary<string, object> Parameters { get; set; } = new();
    public bool IsEnabled { get; set; } = true;
    public int TimeoutMs { get; set; } = 30000;
    public string Description { get; set; } = string.Empty;
}