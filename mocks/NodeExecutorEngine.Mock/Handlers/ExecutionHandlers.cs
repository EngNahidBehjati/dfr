using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Simulation;
using Wolverine;

namespace NodeExecutorEngine.Mock.Handlers;

internal static class ReportDelivery
{
    // Deliberately invalid correlation IDs, never random.
    internal static readonly Guid WrongGraph = Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff1");
    internal static readonly Guid WrongNode = Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff2");

    internal static async Task DispatchAsync(ReportPlan? plan, ExecutorSimulator simulator, IMessageBus bus)
    {
        if (plan is null) return;
        if (plan.Rule.DelayMs > 0)
        {
            await bus.ScheduleAsync(plan, TimeSpan.FromMilliseconds(plan.Rule.DelayMs)).ConfigureAwait(false);
            return;
        }
        await CompleteAsync(plan, simulator, bus).ConfigureAwait(false);
    }

    internal static async Task CompleteAsync(ReportPlan plan, ExecutorSimulator simulator, IMessageBus bus)
    {
        if (!simulator.TryBeginReport(plan)) return;
        bool completed = false;
        try
        {
            if (plan.Rule.Delivery != Delivery.DropReport)
                await PublishAsync(plan, bus).ConfigureAwait(false);
            completed = true;
        }
        finally
        {
            simulator.FinishReport(plan, completed);
        }
    }

    private static async Task PublishAsync(ReportPlan plan, IMessageBus bus)
    {
        var graphId = plan.Rule.Delivery == Delivery.WrongGraphId ? WrongGraph : plan.GraphId;
        var nodeId = plan.Rule.Delivery == Delivery.WrongNodeId ? WrongNode : plan.NodeId;
        var error = plan.Rule.Delivery == Delivery.MissingError ? null : plan.Error;
        var copies = plan.Rule.Delivery == Delivery.Duplicate ? 2 : 1;
        var options = new DeliveryOptions { PartitionKey = graphId.ToString() };
        for (int i = 0; i < copies; i++)
        {
            switch (plan.Kind)
            {
                case ReportKind.Initialized:
                    await bus.PublishAsync(InitializeDataFlowExecutionHandler.CreateSuccess(graphId) with
                    { IsSucceeded = plan.IsSucceeded, Error = error }, options).ConfigureAwait(false);
                    break;
                case ReportKind.Succeeded:
                    await bus.PublishAsync(new NodeExecutionSucceededReport
                    { GraphExecutionId = graphId, NodeId = nodeId }, options).ConfigureAwait(false);
                    break;
                case ReportKind.Failed:
                    await bus.PublishAsync(new NodeExecutionFailedReport
                    { GraphExecutionId = graphId, NodeId = nodeId, Error = error! }, options).ConfigureAwait(false);
                    break;
                case ReportKind.Canceled:
                    await bus.PublishAsync(new NodeExecutionCanceledReport
                    { GraphExecutionId = graphId, NodeId = nodeId, IsSucceeded = plan.IsSucceeded, Error = error }, options).ConfigureAwait(false);
                    break;
                case ReportKind.NotInitialized:
                    await bus.PublishAsync(new GraphInitializationNotRequestedReport
                    { GraphExecutionId = graphId }, options).ConfigureAwait(false);
                    break;
                default: throw new InvalidOperationException($"Unsupported report kind: {plan.Kind}.");
            }
        }
    }
}

public sealed class ExecutionHandlers
{
    public static Task Handle(InitializeDataFlowExecutionCommand command, ExecutorSimulator simulator, IMessageBus bus) =>
        ReportDelivery.DispatchAsync(simulator.Initialize(command), simulator, bus);

    public static Task Handle(ExecuteNodeCommand command, ExecutorSimulator simulator, IMessageBus bus) =>
        ReportDelivery.DispatchAsync(simulator.Execute(command), simulator, bus);

    public static Task Handle(CancelNodeCommand command, ExecutorSimulator simulator, IMessageBus bus) =>
        ReportDelivery.DispatchAsync(simulator.Cancel(command), simulator, bus);

    public static void Handle(DisposeDataFlowExecutionCommand command, ExecutorSimulator simulator) => simulator.Dispose(command);

    public static void Handle(ChangeDataFlowProcessorCommand command, ExecutorSimulator simulator) => simulator.ChangeProcessor(command);

    public static Task Handle(ReportPlan plan, ExecutorSimulator simulator, IMessageBus bus) =>
        ReportDelivery.CompleteAsync(plan, simulator, bus);
}
