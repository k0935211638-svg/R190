using System.Collections.Generic;
using System.Threading.Tasks;
using IndustrialAutomation.Application.Interfaces;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace IndustrialAutomation.Application.UseCases;

public class WorkflowExecutionUseCase
{
    private readonly IMotionHelper _motionHelper;
    private readonly ILogger<WorkflowExecutionUseCase> _logger;

    public WorkflowExecutionUseCase(IMotionHelper motionHelper, ILogger<WorkflowExecutionUseCase> logger)
    {
        _motionHelper = motionHelper;
        _logger = logger;
    }

    public async Task<ActionResult> ExecuteWorkflowAsync(Workflow workflow)
    {
        _logger.LogInformation("開始執行工作流程: {WorkflowName}", workflow.Name);

        try
        {
            workflow.Status = WorkflowStatus.Running;

            foreach (var step in workflow.Steps.Where(s => s.IsEnabled))
            {
                _logger.LogInformation("執行步驟: {StepName} - {ActionType}", step.Name, step.ActionType);

                var result = await _motionHelper.ExecuteStepAsync(step);

                if (!result.IsSuccess)
                {
                    _logger.LogError("步驟執行失敗: {StepName} - {ErrorMessage}", step.Name, result.Message);
                    workflow.Status = WorkflowStatus.Error;
                    return ActionResult.Failure($"工作流程在步驟 '{step.Name}' 失敗: {result.Message}");
                }

                _logger.LogInformation("步驟執行成功: {StepName}", step.Name);
            }

            workflow.Status = WorkflowStatus.Completed;
            _logger.LogInformation("工作流程執行完成: {WorkflowName}", workflow.Name);

            return ActionResult.Success("工作流程執行成功");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "工作流程執行發生異常: {WorkflowName}", workflow.Name);
            workflow.Status = WorkflowStatus.Error;
            return ActionResult.Failure($"工作流程執行異常: {ex.Message}");
        }
    }
}