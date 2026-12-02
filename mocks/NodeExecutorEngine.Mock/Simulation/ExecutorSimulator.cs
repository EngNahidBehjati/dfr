using Microsoft.Extensions.Configuration;
using NodeExecutorEngine.Mock.Contracts;

namespace NodeExecutorEngine.Mock.Simulation;

public sealed class ExecutorSimulator
{
    private enum AttemptStatus { Pending, Publishing, Completed }

    private sealed class NodeAttempt(ReportPlan plan)
    {
        internal ReportPlan Plan { get; } = plan;
        internal AttemptStatus Status { get; set; }
    }

    private sealed class GraphState(ProcessorInfo processor)
    {
        internal ProcessorInfo Processor { get; set; } = processor;
        internal bool ProcessorUnavailable { get; set; }
        internal Dictionary<Guid, NodeAttempt> Attempts { get; } = new();
    }

    private readonly object _gate = new();
    private readonly Dictionary<Guid, GraphState> _graphs = new();
    private readonly ScenarioCatalog _scenarios;

    public ExecutorSimulator(IConfiguration configuration) => _scenarios = new(configuration);

    internal SimulationRule Rule(Guid graphId, Operation operation, Guid? nodeId = null, Guid? userId = null)
    {
        var rule = _scenarios.Resolve(graphId, operation, nodeId);
        return rule.ExpectedUserId.HasValue && rule.ExpectedUserId != userId
            ? rule with
            {
                Outcome = Outcome.Unauthorized,
                // MissingData applies to a successful typed reply, not access denial.
                Delivery = rule.Delivery == Delivery.MissingData ? Delivery.Normal : rule.Delivery
            }
            : rule;
    }

    internal ReportPlan? Initialize(InitializeDataFlowExecutionCommand command)
    {
        var rule = Rule(command.GraphExecutionId, Operation.Initialize, userId: command.UserId);
        if (rule.Delivery == Delivery.DropCommand) return null;
        lock (_gate)
        {
            bool success = rule.Outcome == Outcome.Success;
            if (success && !_graphs.ContainsKey(command.GraphExecutionId))
                _graphs.Add(command.GraphExecutionId, new GraphState(command.ProcessorInfo));
            return new(ReportKind.Initialized, command.GraphExecutionId, Guid.Empty, success,
                success ? null : SimulatedErrors.For(rule.Outcome, rule), rule);
        }
    }

    internal ReportPlan? Execute(ExecuteNodeCommand command)
    {
        var rule = Rule(command.GraphExecutionId, Operation.Execute, command.NodeId, command.UserId);
        if (rule.Delivery == Delivery.DropCommand) return null;
        lock (_gate)
        {
            if (rule.Outcome == Outcome.NotInitialized)
                _graphs.Remove(command.GraphExecutionId);
            if (!_graphs.TryGetValue(command.GraphExecutionId, out var graph))
                return new(ReportKind.NotInitialized, command.GraphExecutionId, Guid.Empty, false, null, rule);

            // A repeated pending command reuses its plan, including after a scheduling failure.
            // No attempt ID exists on the wire, so a command after completion is a new attempt.
            if (graph.Attempts.TryGetValue(command.NodeId, out var existing))
            {
                if (existing.Status == AttemptStatus.Pending) return existing.Plan;
                if (existing.Status == AttemptStatus.Publishing) return null;
            }
            var outcome = graph.ProcessorUnavailable && rule.Outcome == Outcome.Success
                ? Outcome.ProcessorUnavailable : rule.Outcome;
            bool success = outcome == Outcome.Success;
            var plan = new ReportPlan(success ? ReportKind.Succeeded : ReportKind.Failed,
                command.GraphExecutionId, command.NodeId, success,
                success ? null : SimulatedErrors.For(outcome, rule), rule, Guid.NewGuid());
            graph.Attempts[command.NodeId] = new NodeAttempt(plan);
            return plan;
        }
    }

    internal bool TryBeginReport(ReportPlan plan)
    {
        if (plan.AttemptId == Guid.Empty) return true;
        lock (_gate)
        {
            if (_graphs.TryGetValue(plan.GraphId, out var graph) &&
                graph.Attempts.TryGetValue(plan.NodeId, out var attempt) &&
                attempt.Plan.AttemptId == plan.AttemptId)
            {
                if (attempt.Status != AttemptStatus.Pending) return false;
                attempt.Status = AttemptStatus.Publishing;
                return true;
            }
            // Deliberate fault: deliver a stale completion without touching a newer attempt.
            return plan.Rule.AllowLateCompletion;
        }
    }

    internal void FinishReport(ReportPlan plan, bool completed)
    {
        if (plan.AttemptId == Guid.Empty) return;
        lock (_gate)
        {
            if (_graphs.TryGetValue(plan.GraphId, out var graph) &&
                graph.Attempts.TryGetValue(plan.NodeId, out var attempt) &&
                attempt.Plan.AttemptId == plan.AttemptId && attempt.Status == AttemptStatus.Publishing)
                attempt.Status = completed ? AttemptStatus.Completed : AttemptStatus.Pending;
        }
    }

internal ReportPlan? Cancel(CancelNodeCommand command)
{
    var rule = Rule(
        command.GraphExecutionId,
        Operation.Cancel,
        command.NodeId,
        command.UserId);

    if (rule.Delivery == Delivery.DropCommand)
    {
        return null;
    }

    GraphExecutionError? error = rule.Outcome == Outcome.Success
        ? null
        : SimulatedErrors.For(rule.Outcome, rule);

    lock (_gate)
    {
        if (error is null &&
            _graphs.TryGetValue(command.GraphExecutionId, out var graph) &&
            graph.Attempts.TryGetValue(command.NodeId, out var attempt))
        {
            if (attempt.Status == AttemptStatus.Pending)
            {
                graph.Attempts.Remove(command.NodeId);
            }
            else
            {
                error = new GraphExecutionError(
                    "Node execution has already reached report publication.",
                    string.Empty);
            }
        }

        return new ReportPlan(
            ReportKind.Canceled,
            command.GraphExecutionId,
            command.NodeId,
            error is null,
            error,
            rule);
    }
}
    internal void Dispose(DisposeDataFlowExecutionCommand command)
    {
        var rule = Rule(command.GraphExecutionId, Operation.Dispose, userId: command.UserId);
        if (rule.Delivery == Delivery.DropCommand || rule.Outcome != Outcome.Success) return;
        lock (_gate) { _graphs.Remove(command.GraphExecutionId); }
    }

    internal void ChangeProcessor(ChangeDataFlowProcessorCommand command)
    {
        var rule = Rule(command.GraphExecutionId, Operation.ChangeProcessor, userId: command.UserId);
        if (rule.Delivery == Delivery.DropCommand) return;
        lock (_gate)
        {
            if (!_graphs.TryGetValue(command.GraphExecutionId, out var graph)) return;
            if (rule.Outcome == Outcome.Success)
            {
                graph.Processor = command.ProcessorInfo;
                graph.ProcessorUnavailable = false;
            }
            else if (rule.Outcome == Outcome.ProcessorUnavailable)
            {
                graph.ProcessorUnavailable = true;
            }
        }
    }

internal IReadOnlyList<ReportPlan> CancelExecution(
    CancelExecutionCommand command)
{
    var rule = Rule(
        command.DataFlowExecutionId,
        Operation.CancelExecution);

    if (rule.Delivery == Delivery.DropCommand ||
        rule.Outcome != Outcome.Success)
    {
        return [];
    }

    lock (_gate)
    {
        if (!_graphs.TryGetValue(
                command.DataFlowExecutionId,
                out var graph))
        {
            return [];
        }

        var cancellableNodeIds = graph.Attempts
            .Where(pair => pair.Value.Status == AttemptStatus.Pending)
            .Select(pair => pair.Key)
            .ToArray();

        var plans = cancellableNodeIds
            .Select(nodeId => new ReportPlan(
                ReportKind.Canceled,
                command.DataFlowExecutionId,
                nodeId,
                true,
                null,
                new SimulationRule()))
            .ToArray();

        foreach (var nodeId in cancellableNodeIds)
        {
            graph.Attempts.Remove(nodeId);
        }

        return plans;
    }
}

}
