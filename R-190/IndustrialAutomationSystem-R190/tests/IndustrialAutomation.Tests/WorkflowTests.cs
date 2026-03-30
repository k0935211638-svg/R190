using NUnit.Framework;
using IndustrialAutomation.Domain.Entities;
using IndustrialAutomation.Application.UseCases;
using IndustrialAutomation.Application.Interfaces;
using Microsoft.Extensions.Logging;
using Moq;

namespace IndustrialAutomation.Tests;

[TestFixture]
public class WorkflowTests
{
    private Mock<IMotionHelper> _mockMotionHelper;
    private Mock<ILogger<WorkflowExecutionUseCase>> _mockLogger;
    private WorkflowExecutionUseCase _workflowExecutionUseCase;

    [SetUp]
    public void Setup()
    {
        _mockMotionHelper = new Mock<IMotionHelper>();
        _mockLogger = new Mock<ILogger<WorkflowExecutionUseCase>>();
        _workflowExecutionUseCase = new WorkflowExecutionUseCase(_mockMotionHelper.Object, _mockLogger.Object);
    }

    [Test]
    public void Workflow_ShouldCreateSuccessfully()
    {
        var workflow = new Workflow
        {
            Name = "Test Workflow",
            Description = "Test workflow description"
        };

        Assert.That(workflow.Name, Is.EqualTo("Test Workflow"));
        Assert.That(workflow.Steps, Is.Not.Null);
        Assert.That(workflow.Steps.Count, Is.EqualTo(0));
        Assert.That(workflow.Status, Is.EqualTo(WorkflowStatus.Ready));
    }

    [Test]
    public void WorkflowStep_ShouldCreateSuccessfully()
    {
        var step = new WorkflowStep
        {
            Id = 1,
            Name = "Test Step",
            ActionType = WorkflowActionType.Wait,
            Parameters = new Dictionary<string, object> { { "Duration", 1000 } },
            Description = "Test step description"
        };

        Assert.That(step.Name, Is.EqualTo("Test Step"));
        Assert.That(step.ActionType, Is.EqualTo(WorkflowActionType.Wait));
        Assert.That(step.IsEnabled, Is.True);
        Assert.That(step.Parameters.ContainsKey("Duration"), Is.True);
    }

    [Test]
    public void Position_ShouldCreateSuccessfully()
    {
        var position = new Position
        {
            Name = "Test Position",
            X = 100.0,
            Y = 200.0,
            Z = 50.0,
            Type = PositionType.PickPosition
        };

        Assert.That(position.Name, Is.EqualTo("Test Position"));
        Assert.That(position.X, Is.EqualTo(100.0));
        Assert.That(position.Y, Is.EqualTo(200.0));
        Assert.That(position.Z, Is.EqualTo(50.0));
        Assert.That(position.Type, Is.EqualTo(PositionType.PickPosition));
    }
}