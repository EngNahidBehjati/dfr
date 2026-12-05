using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Simulation;
using Wolverine;

namespace NodeExecutorEngine.Mock.Handlers;

internal static class ReportDelivery
{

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

		bool completed = false;

		try
		{
			if (plan.Rule.Delivery != Delivery.DropReport)
			{
				await PublishAsync(
						plan,
						bus,
						journal)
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

		bool isNodeReport = plan.Kind is
			ReportKind.Succeeded or
			ReportKind.Failed or
			ReportKind.Canceled;

		Guid? journalNodeId =
			isNodeReport ? plan.NodeId : null;

		for (int i = 0; i < copies; i++)
		{
			var payload = new
			{
				reportKind = plan.Kind.ToString(),

				graphExecutionId = graphId,

				nodeId = isNodeReport
					? (Guid?)nodeId
					: null,

				plan.IsSucceeded,

				error,

				copyNumber = i + 1
			};

			journal.Record(
				plan.GraphId,
				journalNodeId,
				ExecutionEventType.ReportPublishStarted,
				payload);

			try
			{
				switch (plan.Kind)
				{
					case ReportKind.Initialized:

						await bus.PublishAsync(
							InitializeDataFlowExecutionHandler
								.CreateSuccess(graphId) with
							{
								IsSucceeded = plan.IsSucceeded,
								Error = error
							},
							options).ConfigureAwait(false);

						break;

					case ReportKind.Succeeded:

						await bus.PublishAsync(
							new NodeExecutionSucceededReport
							{
								GraphExecutionId = graphId,
								NodeId = nodeId
							},
							options).ConfigureAwait(false);

						break;

					case ReportKind.Failed:

						await bus.PublishAsync(
							new NodeExecutionFailedReport
							{
								GraphExecutionId = graphId,
								NodeId = nodeId,
								Error = error!
							},
							options).ConfigureAwait(false);

						break;

					case ReportKind.Canceled:

						await bus.PublishAsync(
							new NodeExecutionCanceledReport
							{
								GraphExecutionId = graphId,
								NodeId = nodeId,
								IsSucceeded = plan.IsSucceeded,
								Error = error
							},
							options).ConfigureAwait(false);

						break;

					case ReportKind.NotInitialized:

						await bus.PublishAsync(
							new GraphInitializationNotRequestedReport
							{
								GraphExecutionId = graphId
							},
							options).ConfigureAwait(false);

						break;

					default:

						throw new InvalidOperationException(
							$"Unsupported report kind: {plan.Kind}.");
				}
			}
			catch (Exception exception)
			{
				journal.Record(
					plan.GraphId,
					journalNodeId,
					ExecutionEventType.ReportPublishFailed,
					new
					{
						report = payload,
						exceptionType = exception.GetType().Name,
						exception.Message
					});

				throw;
			}

			journal.Record(
				plan.GraphId,
				journalNodeId,
				ExecutionEventType.ReportPublished,
				payload);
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
            command.GraphExecutionId,
            null,
            ExecutionEventType.InitializeRequested,
            new
            {
                command.UserId,
                command.DataFlowId,
                command.ProcessorInfo
            });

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
            command.GraphExecutionId,
            command.NodeId,
            ExecutionEventType.ExecuteRequested,
            new
            {
                command.UserId,
                command.Config,
                command.DynamicParameters,
                command.PortConnections
            });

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
            command.GraphExecutionId,
            command.NodeId,
            ExecutionEventType.CancelRequested,
            new
            {
                command.UserId
            });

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
            command.GraphExecutionId,
            null,
            ExecutionEventType.DisposeRequested,
            new
            {
                command.UserId
            });

        simulator.Dispose(command);
    }

    public static void Handle(
        ChangeDataFlowProcessorCommand command,
        ExecutorSimulator simulator,
        ExecutionJournal journal)
    {
        journal.Record(
            command.GraphExecutionId,
            null,
            ExecutionEventType.ChangeProcessorRequested,
            new
            {
                command.UserId,
                command.ProcessorInfo
            });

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