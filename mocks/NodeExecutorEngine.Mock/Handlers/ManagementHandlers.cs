using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Simulation;
using Wolverine;

namespace NodeExecutorEngine.Mock.Handlers;

public sealed class ManagementHandlers
{
public static async Task Handle(
    CancelExecutionCommand command,
    ExecutorSimulator simulator,
    IMessageBus bus,
    ExecutionJournal journal)
{
    journal.Record(
        "CommandReceived",
        command.DataFlowExecutionId,
        null,
        command);

    foreach (var plan in simulator.CancelExecution(command))
    {
        await ReportDelivery.DispatchAsync(
                plan,
                simulator,
                bus,
                journal)
            .ConfigureAwait(false);
    }
}
    
public static async Task<IEnumerable<object>> Handle(
    RetryExecutionCommand command,
    ExecutorSimulator simulator,
    ExecutionJournal journal,
    CancellationToken cancellationToken)
{
	journal.Record(
    "CommandReceived",
    command.DataFlowExecutionId,
    null,
    command);
        var rule = simulator.Rule(command.DataFlowExecutionId, Operation.Retry, userId: command.UserId);
        if (!await ReplyDelivery.ShouldReplyAsync(rule, cancellationToken).ConfigureAwait(false)) return [];
        bool success = rule.Outcome == Outcome.Success;
        var report = new RetryExecutionReport
        {
            DataFlowExecutionId = ReplyDelivery.GraphId(command.DataFlowExecutionId, rule),
            NewDataFlowExecutionId = success && rule.Delivery != Delivery.MissingData ? Guid.NewGuid() : null,
            IsSucceeded = success,
            ErrorMessage = ReplyDelivery.Error(rule, success)?.ErrorMessage
        };
        return ReplyDelivery.Replies(report, rule);
    }
}
