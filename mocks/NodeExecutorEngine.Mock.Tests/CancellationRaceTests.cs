using Microsoft.Extensions.Configuration;
using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Simulation;
using Xunit;

namespace NodeExecutorEngine.Mock.Tests;

public sealed class CancellationRaceTests
{
    private static readonly Guid GraphId = Guid.NewGuid();

    private static readonly Guid NodeId = Guid.NewGuid();

    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void Cancel_ShouldPreventCompletion_WhenCancellationWins()
    {
        var simulator = CreateSimulator();

        var execution = BeginExecution(simulator);

        var cancellation = Assert.IsType<ReportPlan>(
            simulator.Cancel(CreateCancelCommand()));

        Assert.True(cancellation.IsSucceeded);
        Assert.Null(cancellation.Error);

        Assert.False(simulator.TryBeginReport(execution));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cancel_ShouldFail_WhenCompletionWins(
        bool alreadyCompleted)
    {
        var simulator = CreateSimulator();

        var execution = BeginExecution(simulator);

        Assert.True(simulator.TryBeginReport(execution));

        if (alreadyCompleted)
        {
            simulator.FinishReport(execution, completed: true);
        }

        var cancellation = Assert.IsType<ReportPlan>(
            simulator.Cancel(CreateCancelCommand()));

        Assert.False(cancellation.IsSucceeded);
        Assert.NotNull(cancellation.Error);
    }

    [Fact]
    public void Cancel_ShouldSucceed_WhenPublishingFailsAndAttemptReturnsToPending()
    {
        var simulator = CreateSimulator();

        var execution = BeginExecution(simulator);

        Assert.True(simulator.TryBeginReport(execution));

        simulator.FinishReport(execution, completed: false);

        var cancellation = Assert.IsType<ReportPlan>(
            simulator.Cancel(CreateCancelCommand()));

        Assert.True(cancellation.IsSucceeded);

        Assert.False(simulator.TryBeginReport(execution));
    }

    [Fact]
    public void CancelExecution_ShouldNotCancelPublishingAttempts()
    {
        var simulator = CreateSimulator();

        var execution = BeginExecution(simulator);

        Assert.True(simulator.TryBeginReport(execution));

        var reports = simulator.CancelExecution(
            new CancelExecutionCommand
            {
                ExecutionSource = "TEST",
                DataFlowId = GraphId,
                DataFlowExecutionId = GraphId
            });

        Assert.Empty(reports);
    }

    private static ExecutorSimulator CreateSimulator()
    {
        var configuration = new ConfigurationBuilder().Build();

        var simulator = new ExecutorSimulator(configuration);

        var initialization = Assert.IsType<ReportPlan>(
            simulator.Initialize(
                new InitializeDataFlowExecutionCommand
                {
                    GraphExecutionId = GraphId,
                    DataFlowId = GraphId,
                    UserId = UserId,
                    ProcessorInfo = new ProcessorInfo
                    {
                        ProcessorType = "SYSTEM_DEFAULT_PROCESSOR",
                        ProcessorId = null
                    }
                }));

        Assert.True(initialization.IsSucceeded);

        return simulator;
    }

    private static ReportPlan BeginExecution(
        ExecutorSimulator simulator)
    {
        return Assert.IsType<ReportPlan>(
            simulator.Execute(
                new ExecuteNodeCommand
                {
                    GraphExecutionId = GraphId,
                    NodeId = NodeId,
                    UserId = UserId,
                    Config = "{}",
                    PortConnections = null,
                    DynamicParameters = []
                }));
    }

    private static CancelNodeCommand CreateCancelCommand()
    {
        return new CancelNodeCommand
        {
            GraphExecutionId = GraphId,
            NodeId = NodeId,
            UserId = UserId
        };
    }
}
