using System;
using System.Collections.Generic;
using System.Linq;

namespace ToroTech.Core.Domain
{
    /// <summary>
    /// Workflow model containing an ordered list of steps.
    /// Based on ZMotion's most complete implementation with Clone, Validate, Progress.
    /// </summary>
    public class Workflow
    {
        public string Name { get; set; }
        public List<WorkflowStep> Steps { get; set; }
        public WorkflowStatus Status { get; set; }
        public int CurrentStepIndex { get; set; }
        public DateTime? StartedAt { get; set; }
        public DateTime? CompletedAt { get; set; }

        public Workflow()
        {
            Steps = new List<WorkflowStep>();
            Status = WorkflowStatus.Ready;
            CurrentStepIndex = -1;
        }

        public Workflow(string name, IEnumerable<WorkflowStep> steps = null)
        {
            Name = name;
            Steps = steps != null ? new List<WorkflowStep>(steps) : new List<WorkflowStep>();
            Status = WorkflowStatus.Ready;
            CurrentStepIndex = -1;
        }

        /// <summary>
        /// Progress percentage (0.0 ~ 1.0).
        /// </summary>
        public double Progress
        {
            get
            {
                if (Steps == null || Steps.Count == 0)
                    return 0.0;

                int completed = 0;
                for (int i = 0; i < Steps.Count; i++)
                {
                    if (Steps[i].Status == WorkflowStatus.Completed)
                        completed++;
                }
                return (double)completed / Steps.Count;
            }
        }

        /// <summary>
        /// Current step being executed, or null if not running.
        /// </summary>
        public WorkflowStep CurrentStep
        {
            get
            {
                if (CurrentStepIndex >= 0 && CurrentStepIndex < Steps.Count)
                    return Steps[CurrentStepIndex];
                return null;
            }
        }

        /// <summary>
        /// Validate the workflow before execution.
        /// </summary>
        public Result Validate()
        {
            if (string.IsNullOrWhiteSpace(Name))
                return Result.Failure("Workflow name is required.");

            if (Steps == null || Steps.Count == 0)
                return Result.Failure("Workflow must have at least one step.");

            for (int i = 0; i < Steps.Count; i++)
            {
                var step = Steps[i];
                if (string.IsNullOrWhiteSpace(step.Name))
                    return Result.Failure(string.Format("Step {0} has no name.", i));
                if (string.IsNullOrWhiteSpace(step.ActionType))
                    return Result.Failure(string.Format("Step '{0}' has no action type.", step.Name));
            }

            return Result.Success();
        }

        /// <summary>
        /// Reset all steps to Ready status for re-execution.
        /// </summary>
        public void Reset()
        {
            Status = WorkflowStatus.Ready;
            CurrentStepIndex = -1;
            StartedAt = null;
            CompletedAt = null;

            if (Steps != null)
            {
                for (int i = 0; i < Steps.Count; i++)
                {
                    Steps[i].Status = WorkflowStatus.Ready;
                    Steps[i].ErrorMessage = null;
                    Steps[i].RetryCount = 0;
                }
            }
        }

        /// <summary>
        /// Deep clone the workflow with all steps reset to Ready.
        /// </summary>
        public Workflow Clone()
        {
            var cloned = new Workflow
            {
                Name = Name,
                Status = WorkflowStatus.Ready,
                CurrentStepIndex = -1,
                Steps = new List<WorkflowStep>()
            };

            if (Steps != null)
            {
                for (int i = 0; i < Steps.Count; i++)
                {
                    cloned.Steps.Add(Steps[i].Clone());
                }
            }

            return cloned;
        }
    }
}
