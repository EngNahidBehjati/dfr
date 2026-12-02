using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Simulation;

namespace NodeExecutorEngine.Mock.Handlers;

internal static class ReplyDelivery
{

	internal static async Task<bool> ShouldReplyAsync(
    SimulationRule rule,
    ExecutionJournal journal,
    Guid graphId,
    Guid? nodeId,
    object command,
    CancellationToken cancellationToken)
{
    if (rule.Delivery == Delivery.DropCommand)
    {
        journal.Record(
            "CommandIgnored",
            graphId,
            nodeId,
            command);

        return false;
    }

    if (rule.DelayMs > 0)
    {
        await Task.Delay(
                rule.DelayMs,
                cancellationToken)
            .ConfigureAwait(false);
    }

    if (rule.Delivery == Delivery.DropReport)
    {
        journal.Record(
            "ReplySuppressed",
            graphId,
            nodeId,
            command);

        return false;
    }

    return true;
}
    internal static IReadOnlyList<object> PrepareReplies(
        object response,
        SimulationRule rule,
        ExecutionJournal journal,
        Guid graphId,
        Guid? nodeId)
    {
        var replies = rule.Delivery == Delivery.Duplicate
            ? new[] { response, response }
            : new[] { response };

        foreach (var reply in replies)
        {
            journal.Record(
                "ReplyPrepared",
                graphId,
                nodeId,
                reply);
        }

        return replies;
    }
}
