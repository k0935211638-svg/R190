using System;
using System.Threading;
using System.Threading.Tasks;
using ToroTech.Core.Domain;

namespace ToroTech.Core.Application
{
    /// <summary>
    /// Workflow execution engine contract.
    /// </summary>
    public interface IWorkflowExecutor
    {
        Task<Result> ExecuteAsync(Workflow workflow, CancellationToken ct = default);
        void Pause();
        void Resume();
        void Stop();
        WorkflowStatus CurrentStatus { get; }
        event EventHandler<WorkflowStepEventArgs> StepCompleted;
        event EventHandler<WorkflowCompletedEventArgs> WorkflowCompleted;
    }

    public class WorkflowStepEventArgs : EventArgs
    {
        public WorkflowStep Step { get; }
        public int StepIndex { get; }
        public bool IsSuccess { get; }

        public WorkflowStepEventArgs(WorkflowStep step, int stepIndex, bool isSuccess)
        {
            Step = step;
            StepIndex = stepIndex;
            IsSuccess = isSuccess;
        }
    }

    public class WorkflowCompletedEventArgs : EventArgs
    {
        public Workflow Workflow { get; }
        public bool IsSuccess { get; }
        public string ErrorMessage { get; }

        public WorkflowCompletedEventArgs(Workflow workflow, bool isSuccess, string errorMessage = null)
        {
            Workflow = workflow;
            IsSuccess = isSuccess;
            ErrorMessage = errorMessage;
        }
    }
}
