using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Simulation;

namespace NodeExecutorEngine.Mock.Handlers;

public sealed class QueryHandlers
{
    public static async Task<IEnumerable<object>> Handle(
        ExecuteTableQueryCommand command,
        ExecutorSimulator simulator,
        ExecutionJournal journal,
        CancellationToken cancellationToken)
    {
        journal.Record(
            "CommandReceived",
            command.GraphExecutionId,
            command.NodeId,
            command);

        var rule = simulator.Rule(
            command.GraphExecutionId,
            Operation.Query,
            command.NodeId,
            command.UserId);

if (!await ReplyDelivery.ShouldReplyAsync(
        rule,
        journal,
        command.GraphExecutionId,
        command.NodeId,
        command,
        cancellationToken)
    .ConfigureAwait(false))
{
    return [];
}
        var report = ReplySimulation.Create(
            command,
            rule);

        return ReplyDelivery.PrepareReplies(
            report,
            rule,
            journal,
            command.GraphExecutionId,
            command.NodeId);
    }

    public static async Task<IEnumerable<object>> Handle(
        CalculateRowCountCommand command,
        ExecutorSimulator simulator,
        ExecutionJournal journal,
        CancellationToken cancellationToken)
    {
        journal.Record(
            "CommandReceived",
            command.GraphExecutionId,
            command.NodeId,
            command);

        var rule = simulator.Rule(
            command.GraphExecutionId,
            Operation.RowCount,
            command.NodeId,
            command.UserId);

if (!await ReplyDelivery.ShouldReplyAsync(
        rule,
        journal,
        command.GraphExecutionId,
        command.NodeId,
        command,
        cancellationToken)
    .ConfigureAwait(false))
{
    return [];
}
        var report = ReplySimulation.Create(
            command,
            rule);

        return ReplyDelivery.PrepareReplies(
            report,
            rule,
            journal,
            command.GraphExecutionId,
            command.NodeId);
    }
}
