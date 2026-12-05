using Microsoft.Extensions.Configuration;
using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Simulation;
using Xunit;

namespace NodeExecutorEngine.Mock.Tests;

public sealed class ControlledCompletionTests
{
    private static readonly Guid GraphId = Guid.NewGuid();

    private static readonly Guid NodeId = Guid.NewGuid();

    private static readonly Guid UserId = Guid.NewGuid();

    [Fact]
    public void HeldReport_ShouldRequireExplicitRelease()
    {
        var simulator = CreateSimulator();

        var plan = Execute(simulator);

        Assert.Equal(Delivery.Hold, plan.Rule.Delivery);

        Assert.False(simulator.TryBeginReport(plan));

        var claimed = Assert.IsType<ReportPlan>(
            simulator.TryClaimHeldReport(GraphId, NodeId));

        Assert.Equal(plan.AttemptId, claimed.AttemptId);
    }

    [Fact]
    public void HeldReport_ShouldNotBeClaimedTwice()
    {
        var simulator = CreateSimulator();

        Execute(simulator);

        var first = simulator.TryClaimHeldReport(
            GraphId, NodeId);

        var second = simulator.TryClaimHeldReport(
            GraphId, NodeId);

        Assert.NotNull(first);

        Assert.Null(second);
    }

    [Fact]
    public void CompletedReport_ShouldNotBeReleasedAgain()
    {
        var simulator = CreateSimulator();

        Execute(simulator);

        var plan = Assert.IsType<ReportPlan>(
            simulator.TryClaimHeldReport(GraphId, NodeId));

        simulator.FinishReport(
            plan,
            completed: true);

        Assert.Null(
            simulator.TryClaimHeldReport(GraphId, NodeId));
    }

    [Fact]
    public void FailedPublication_ShouldReturnReportToPending()
    {
        var simulator = CreateSimulator();

        Execute(simulator);

        var plan = Assert.IsType<ReportPlan>(
            simulator.TryClaimHeldReport(GraphId, NodeId));

        simulator.FinishReport(
            plan,
            completed: false);

        var retry = Assert.IsType<ReportPlan>(
            simulator.TryClaimHeldReport(GraphId, NodeId));

        Assert.Equal(plan.AttemptId, retry.AttemptId);
    }

    [Fact]
    public void Cancel_ShouldPreventRelease_WhenCancellationWins()
    {
        var simulator = CreateSimulator();

        Execute(simulator);

        var cancellation = Assert.IsType<ReportPlan>(
            simulator.Cancel(CreateCancelCommand()));

        Assert.True(cancellation.IsSucceeded);

        Assert.Null(
            simulator.TryClaimHeldReport(GraphId, NodeId));
    }

    [Fact]
    public void Cancel_ShouldFail_WhenReleaseWins()
    {
        var simulator = CreateSimulator();

        Execute(simulator);

        Assert.NotNull(
            simulator.TryClaimHeldReport(GraphId, NodeId));

        var cancellation = Assert.IsType<ReportPlan>(
            simulator.Cancel(CreateCancelCommand()));

        Assert.False(cancellation.IsSucceeded);
    }

    [Fact]
    public void NormalReport_ShouldNotBeClaimedAsHeld()
    {
        var simulator = CreateSimulator(
            delivery: Delivery.Normal);

        var plan = Execute(simulator);

        Assert.Null(
            simulator.TryClaimHeldReport(GraphId, NodeId));

        Assert.True(simulator.TryBeginReport(plan));
    }

    [Fact]
    public void Release_ShouldHaveOnlyOneWinner_WhenConcurrent()
    {
        var simulator = CreateSimulator();

        Execute(simulator);

        int successfulClaims = 0;

        Parallel.For(0, 100, _ =>
        {
            var plan = simulator.TryClaimHeldReport(
                GraphId, NodeId);

            if (plan is not null)
            {
                Interlocked.Increment(
                    ref successfulClaims);
            }
        });

        Assert.Equal(1, successfulClaims);
    }

    private static ExecutorSimulator CreateSimulator(
        Delivery delivery = Delivery.Hold)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["MockExecutor:Rules:0:GraphId"] =
                        GraphId.ToString(),

                    ["MockExecutor:Rules:0:Operation"] =
                        "Execute",

                    ["MockExecutor:Rules:0:Delivery"] =
                        delivery.ToString()
                })
            .Build();

        var simulator = new ExecutorSimulator(
            configuration);

        var initialization = Assert.IsType<ReportPlan>(
            simulator.Initialize(
                new InitializeDataFlowExecutionCommand
                {
                    GraphExecutionId = GraphId,

                    DataFlowId = GraphId,

                    UserId = UserId,

                    ProcessorInfo = new ProcessorInfo
                    {
                        ProcessorType =
                            "SYSTEM_DEFAULT_PROCESSOR",

                        ProcessorId = null
                    }
                }));

        Assert.True(initialization.IsSucceeded);

        return simulator;
    }

    private static ReportPlan Execute(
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
