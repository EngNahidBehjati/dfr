using Microsoft.Extensions.Configuration;
using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Simulation;
using Xunit;

namespace NodeExecutorEngine.Mock.Tests;

public sealed class ExecutorInitializationTests
{
    private static readonly Guid GraphId = new(
        "10000000-0000-4000-8000-000000000001");

    private static readonly Guid UserId = new(
        "20000000-0000-4000-8000-000000000001");

    private static readonly Guid NodeId = new(
        "30000000-0000-4000-8000-000000000001");

    [Theory]
    [InlineData(
        "PROCESSOR_LIST",
        "50000000-0000-4000-8000-000000000001")]
    [InlineData("SYSTEM_DEFAULT_PROCESSOR", null)]
    public void Initialize_ShouldAllowExecution_WhenSuccessful(
        string processorType,
        string? processorId)
    {
        var simulator = CreateSimulator();

        var command = CreateInitializationCommand(
            GraphId,
            processorType,
            processorId is null
                ? null
                : Guid.Parse(processorId));

        var report = Assert.IsType<ReportPlan>(
            simulator.Initialize(command));

        Assert.Equal(ReportKind.Initialized, report.Kind);
        Assert.Equal(GraphId, report.GraphId);
        Assert.True(report.IsSucceeded);
        Assert.Null(report.Error);

        var execution = Assert.IsType<ReportPlan>(
            simulator.Execute(CreateExecutionCommand(GraphId)));

        Assert.Equal(ReportKind.Succeeded, execution.Kind);
        Assert.True(execution.IsSucceeded);
    }

    [Theory]
    [InlineData(1, Outcome.Failure)]
    [InlineData(2, Outcome.Unauthorized)]
    [InlineData(3, Outcome.ProcessorUnavailable)]
    public void Initialize_ShouldNotCreateGraph_WhenUnsuccessful(
        int scenarioNumber,
        Outcome expectedOutcome)
    {
        var simulator = CreateSimulator();

        var graphId = ScenarioId(scenarioNumber);

        var report = Assert.IsType<ReportPlan>(
            simulator.Initialize(
                CreateInitializationCommand(graphId)));

        Assert.Equal(ReportKind.Initialized, report.Kind);
        Assert.Equal(graphId, report.GraphId);
        Assert.Equal(expectedOutcome, report.Rule.Outcome);
        Assert.False(report.IsSucceeded);
        Assert.NotNull(report.Error);

        var execution = Assert.IsType<ReportPlan>(
            simulator.Execute(CreateExecutionCommand(graphId)));

        Assert.Equal(
            ReportKind.NotInitialized,
            execution.Kind);
    }

    [Fact]
    public void Initialize_ShouldPreservePendingExecution_WhenRepeated()
    {
        var simulator = CreateSimulator();

        var command = CreateInitializationCommand(GraphId);

        var firstInitialization = Assert.IsType<ReportPlan>(
            simulator.Initialize(command));

        Assert.True(firstInitialization.IsSucceeded);

        var firstExecution = Assert.IsType<ReportPlan>(
            simulator.Execute(CreateExecutionCommand(GraphId)));

        var secondInitialization = Assert.IsType<ReportPlan>(
            simulator.Initialize(command));

        Assert.True(secondInitialization.IsSucceeded);

        var secondExecution = Assert.IsType<ReportPlan>(
            simulator.Execute(CreateExecutionCommand(GraphId)));

        Assert.Equal(
            firstExecution.AttemptId,
            secondExecution.AttemptId);
    }

    [Fact]
    public void Initialize_ShouldNotInitializeOtherGraphs()
    {
        var simulator = CreateSimulator();

        var otherGraphId = Guid.NewGuid();

        var initialization = Assert.IsType<ReportPlan>(
            simulator.Initialize(
                CreateInitializationCommand(GraphId)));

        Assert.True(initialization.IsSucceeded);

        var initializedGraphExecution = Assert.IsType<ReportPlan>(
            simulator.Execute(CreateExecutionCommand(GraphId)));

        var otherGraphExecution = Assert.IsType<ReportPlan>(
            simulator.Execute(
                CreateExecutionCommand(otherGraphId)));

        Assert.Equal(
            ReportKind.Succeeded,
            initializedGraphExecution.Kind);

        Assert.Equal(
            ReportKind.NotInitialized,
            otherGraphExecution.Kind);
    }

    [Fact]
    public void Initialize_ShouldNotCreateGraph_WhenCommandIsDropped()
    {
        var simulator = CreateSimulator();

        var graphId = ScenarioId(36);

        var report = simulator.Initialize(
            CreateInitializationCommand(graphId));

        Assert.Null(report);

        var execution = Assert.IsType<ReportPlan>(
            simulator.Execute(CreateExecutionCommand(graphId)));

        Assert.Equal(
            ReportKind.NotInitialized,
            execution.Kind);
    }

    [Fact]
    public void Initialize_ShouldCreateGraph_WhenReportIsDropped()
    {
        var simulator = CreateSimulator();

        var graphId = ScenarioId(5);

        var report = Assert.IsType<ReportPlan>(
            simulator.Initialize(
                CreateInitializationCommand(graphId)));

        Assert.True(report.IsSucceeded);

        Assert.Equal(
            Delivery.DropReport,
            report.Rule.Delivery);

        var execution = Assert.IsType<ReportPlan>(
            simulator.Execute(CreateExecutionCommand(graphId)));

        Assert.Equal(
            ReportKind.Succeeded,
            execution.Kind);
    }

    private static ExecutorSimulator CreateSimulator()
    {
        return new ExecutorSimulator(
            new ConfigurationBuilder().Build());
    }

    private static Guid ScenarioId(int number)
    {
        return Guid.Parse(
            FormattableString.Invariant(
                $"a6000000-0000-4000-8000-{number:D12}"));
    }

    private static InitializeDataFlowExecutionCommand
        CreateInitializationCommand(
            Guid graphId,
            string processorType = "SYSTEM_DEFAULT_PROCESSOR",
            Guid? processorId = null)
    {
        return new InitializeDataFlowExecutionCommand
        {
            GraphExecutionId = graphId,
            DataFlowId = graphId,
            UserId = UserId,
            ProcessorInfo = new ProcessorInfo
            {
                ProcessorType = processorType,
                ProcessorId = processorId
            }
        };
    }

    private static ExecuteNodeCommand CreateExecutionCommand(
        Guid graphId)
    {
        return new ExecuteNodeCommand
        {
            GraphExecutionId = graphId,
            UserId = UserId,
            NodeId = NodeId,
            Config = "{}",
            PortConnections = null,
            DynamicParameters = []
        };
    }
}
