using System.Collections.Generic;

namespace ToroTech.Core.Domain
{
    /// <summary>
    /// A single step in a workflow. ActionType is string-based for extensibility
    /// (each project defines its own action types).
    /// </summary>
    public class WorkflowStep
    {
        public string Name { get; set; }
        public string ActionType { get; set; }
        public Dictionary<string, string> Parameters { get; set; }
        public WorkflowStatus Status { get; set; }
        public string ErrorMessage { get; set; }
        public int RetryCount { get; set; }

        public WorkflowStep()
        {
            Parameters = new Dictionary<string, string>();
            Status = WorkflowStatus.Ready;
        }

        public WorkflowStep(string name, string actionType, Dictionary<string, string> parameters = null)
        {
            Name = name;
            ActionType = actionType;
            Parameters = parameters ?? new Dictionary<string, string>();
            Status = WorkflowStatus.Ready;
        }

        public string GetParameter(string key, string defaultValue = null)
        {
            if (Parameters != null && Parameters.TryGetValue(key, out var value))
                return value;
            return defaultValue;
        }

        public WorkflowStep Clone()
        {
            return new WorkflowStep
            {
                Name = Name,
                ActionType = ActionType,
                Parameters = Parameters != null ? new Dictionary<string, string>(Parameters) : new Dictionary<string, string>(),
                Status = WorkflowStatus.Ready,
                ErrorMessage = null,
                RetryCount = 0
            };
        }
    }
}
