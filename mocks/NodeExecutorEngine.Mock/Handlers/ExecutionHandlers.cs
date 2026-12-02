using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Simulation;
using Wolverine;

namespace NodeExecutorEngine.Mock.Handlers;

internal static class ReportDelivery
{
    internal static readonly Guid WrongGraph =
        Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff1");

    internal static readonly Guid WrongNode =
        Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff2");

    internal static async Task DispatchAsync(
        ReportPlan? plan,
        ExecutorSimulator simulator,
        IMessageBus bus,
        ExecutionJournal journal)
    {
        if (plan is null)
        {
            return;
        }

        if (plan.Rule.DelayMs > 0)
        {
            await bus.ScheduleAsync(
                    plan,
                    TimeSpan.FromMilliseconds(plan.Rule.DelayMs))
                .ConfigureAwait(false);

            return;
        }

        await CompleteAsync(plan, simulator, bus, journal)
            .ConfigureAwait(false);
    }

    internal static async Task CompleteAsync(
        ReportPlan plan,
        ExecutorSimulator simulator,
        IMessageBus bus,
        ExecutionJournal journal)
    {
        if (!simulator.TryBeginReport(plan))
        {
            return;
        }

        var completed = false;

        try
        {
            if (plan.Rule.Delivery != Delivery.DropReport)
            {
                await PublishAsync(plan, bus, journal)
                    .ConfigureAwait(false);
            }

            completed = true;
        }
        finally
        {
            simulator.FinishReport(plan, completed);
        }
    }

    private static async Task PublishAsync(
        ReportPlan plan,
        IMessageBus bus,
        ExecutionJournal journal)
    {
        var graphId =
            plan.Rule.Delivery == Delivery.WrongGraphId
                ? WrongGraph
                : plan.GraphId;

        var nodeId =
            plan.Rule.Delivery == Delivery.WrongNodeId
                ? WrongNode
                : plan.NodeId;

        var error =
            plan.Rule.Delivery == Delivery.MissingError
                ? null
                : plan.Error;

        var copies =
            plan.Rule.Delivery == Delivery.Duplicate
                ? 2
                : 1;

        var options = new DeliveryOptions
        {
            PartitionKey = graphId.ToString()
        };

        for (var i = 0; i < copies; i++)
        {
            switch (plan.Kind)
            {
                case ReportKind.Initialized:

                    await PublishObservedAsync(
                            InitializeDataFlowExecutionHandler
                                .CreateSuccess(graphId) with
                            {
                                IsSucceeded = plan.IsSucceeded,
                                Error = error
                            },
                            plan,
                            bus,
                            options,
                            journal)
                        .ConfigureAwait(false);

                    break;

                case ReportKind.Succeeded:

                    await PublishObservedAsync(
                            new NodeExecutionSucceededReport
                            {
                                GraphExecutionId = graphId,
                                NodeId = nodeId
                            },
                            plan,
                            bus,
                            options,
                            journal)
                        .ConfigureAwait(false);

                    break;

                case ReportKind.Failed:

                    await PublishObservedAsync(
                            new NodeExecutionFailedReport
                            {
                                GraphExecutionId = graphId,
                                NodeId = nodeId,
                                Error = error!
                            },
                            plan,
                            bus,
                            options,
                            journal)
                        .ConfigureAwait(false);

                    break;

                case ReportKind.Canceled:

                    await PublishObservedAsync(
                            new NodeExecutionCanceledReport
                            {
                                GraphExecutionId = graphId,
                                NodeId = nodeId,
                                IsSucceeded = plan.IsSucceeded,
                                Error = error
                            },
                            plan,
                            bus,
                            options,
                            journal)
                        .ConfigureAwait(false);

                    break;

                case ReportKind.NotInitialized:

                    await PublishObservedAsync(
                            new GraphInitializationNotRequestedReport
                            {
                                GraphExecutionId = graphId
                            },
                            plan,
                            bus,
                            options,
                            journal)
                        .ConfigureAwait(false);

                    break;

                default:

                    throw new InvalidOperationException(
                        $"Unsupported report kind: {plan.Kind}.");
            }
        }
    }

    private static async Task PublishObservedAsync<T>(
        T report,
        ReportPlan plan,
        IMessageBus bus,
        DeliveryOptions options,
        ExecutionJournal journal)
        where T : class
    {
        Guid? nodeId = plan.NodeId == Guid.Empty
            ? null
            : plan.NodeId;

        journal.Record(
            "ReportPublishRequested",
            plan.GraphId,
            nodeId,
            report);

        await bus.PublishAsync(report, options)
            .ConfigureAwait(false);

        journal.Record(
            "ReportPublishReturned",
            plan.GraphId,
            nodeId,
            report);
    }
}

public sealed class ExecutionHandlers
{
    public static Task Handle(
        InitializeDataFlowExecutionCommand command,
        ExecutorSimulator simulator,
        IMessageBus bus,
        ExecutionJournal journal)
    {
        journal.Record(
            "CommandReceived",
            command.GraphExecutionId,
            null,
            command);

        return ReportDelivery.DispatchAsync(
            simulator.Initialize(command),
            simulator,
            bus,
            journal);
    }

    public static Task Handle(
        ExecuteNodeCommand command,
        ExecutorSimulator simulator,
        IMessageBus bus,
        ExecutionJournal journal)
    {
        journal.Record(
            "CommandReceived",
            command.GraphExecutionId,
            command.NodeId,
            command);

        return ReportDelivery.DispatchAsync(
            simulator.Execute(command),
            simulator,
            bus,
            journal);
    }

    public static Task Handle(
        CancelNodeCommand command,
        ExecutorSimulator simulator,
        IMessageBus bus,
        ExecutionJournal journal)
    {
        journal.Record(
            "CommandReceived",
            command.GraphExecutionId,
            command.NodeId,
            command);

        return ReportDelivery.DispatchAsync(
            simulator.Cancel(command),
            simulator,
            bus,
            journal);
    }

    public static void Handle(
        DisposeDataFlowExecutionCommand command,
        ExecutorSimulator simulator,
        ExecutionJournal journal)
    {
        journal.Record(
            "CommandReceived",
            command.GraphExecutionId,
            null,
            command);

        simulator.Dispose(command);
    }

    public static void Handle(
        ChangeDataFlowProcessorCommand command,
        ExecutorSimulator simulator,
        ExecutionJournal journal)
    {
        journal.Record(
            "CommandReceived",
            command.GraphExecutionId,
            null,
            command);

        simulator.ChangeProcessor(command);
    }

    public static Task Handle(
        ReportPlan plan,
        ExecutorSimulator simulator,
        IMessageBus bus,
        ExecutionJournal journal)
    {
        return ReportDelivery.CompleteAsync(
            plan,
            simulator,
            bus,
            journal);
    }
}
