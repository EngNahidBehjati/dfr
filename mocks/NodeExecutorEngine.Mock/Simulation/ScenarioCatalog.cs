using Dfr.MockData;
using System.Globalization;
using Microsoft.Extensions.Configuration;

namespace NodeExecutorEngine.Mock.Simulation;

public enum Operation
{
    Initialize, Execute, Cancel, Dispose, ChangeProcessor,
    Query, RowCount, Retry, CancelExecution
}

public enum Outcome
{
    Success, Failure, Unauthorized, ProcessorUnavailable,
    InvalidConfiguration, InvalidDynamicParameters, NotInitialized, Empty
}

public enum Delivery
{
    Normal, DropCommand, DropReport, Duplicate, WrongGraphId, WrongNodeId, WrongPortId, MissingError, MissingData
}

public sealed record SimulationRule(
    Outcome Outcome = Outcome.Success,
    Delivery Delivery = Delivery.Normal,
    int DelayMs = 0,
    bool AllowLateCompletion = false,
    string? ErrorMessage = null,
    string? StackTrace = null,
    Guid? ExpectedUserId = null);

internal sealed class ScenarioCatalog
{
    private const int TimeoutScenarioDelayMs = 10_000;
    private static readonly Guid NodeA =
    ScenarioIds.ComplexPipelineNodeAId;

private static readonly Guid NodeB =
    ScenarioIds.ComplexPipelineNodeBId;
    private readonly Dictionary<(Guid GraphId, Operation Operation, Guid? NodeId), SimulationRule> _rules = new();
    private static readonly SimulationRule Default = new();

    internal ScenarioCatalog(IConfiguration configuration)
    {
        AddBuiltIns();

ValidateBuiltInScenarioCoverage();
        var configuredKeys = new HashSet<(Guid GraphId, Operation Operation, Guid? NodeId)>();
        foreach (var section in configuration.GetSection("MockExecutor:Rules").GetChildren())
        {
            var graphId = Guid.Parse(Required(section, "GraphId"));
            var operation = ParseEnum<Operation>(Required(section, "Operation"));
            Guid? nodeId = section["NodeId"] is { Length: > 0 } value ? Guid.Parse(value) : null;
            var outcome = ParseEnum<Outcome>(section["Outcome"] ?? "Success");
            var delivery = ParseEnum<Delivery>(section["Delivery"] ?? "Normal");
            var delay = int.Parse(section["DelayMs"] ?? "0", CultureInfo.InvariantCulture);
            var late = bool.Parse(section["AllowLateCompletion"] ?? "false");
            Guid? expectedUserId = section["ExpectedUserId"] is { Length: > 0 } user ? Guid.Parse(user) : null;
            var rule = new SimulationRule(outcome, delivery, delay, late, section["ErrorMessage"], section["StackTrace"], expectedUserId);
            Validate(operation, nodeId, rule);
            if (graphId == Guid.Empty || nodeId == Guid.Empty || expectedUserId == Guid.Empty)
                throw new InvalidOperationException("Scenario IDs cannot be empty GUIDs.");
            var key = (graphId, operation, nodeId);
            if (!configuredKeys.Add(key))
                throw new InvalidOperationException($"Duplicate configured scenario rule: {key}.");
            _rules[key] = rule;
        }
    }

private void ValidateBuiltInScenarioCoverage()
{
    var expected = ScenarioIds
        .GetExecutorScenarioIds()
        .ToHashSet();

    var actual = _rules.Keys
        .Select(key => key.GraphId)
        .ToHashSet();

    if (expected.SetEquals(actual))
    {
        return;
    }

    var missing = expected
        .Except(actual)
        .OrderBy(id => id);

    var unexpected = actual
        .Except(expected)
        .OrderBy(id => id);

    throw new InvalidOperationException(
        "Executor scenario catalog is inconsistent. " +
        $"Missing: {string.Join(", ", missing)}. " +
        $"Unexpected: {string.Join(", ", unexpected)}.");
}

    internal SimulationRule Resolve(Guid graphId, Operation operation, Guid? nodeId = null)
    {
        if (nodeId.HasValue && _rules.TryGetValue((graphId, operation, nodeId), out var nodeRule))
            return nodeRule;
        return _rules.GetValueOrDefault((graphId, operation, null), Default);
    }

    private void AddBuiltIns()
    {
        Add(1, Operation.Initialize, new(Outcome.Failure));
        Add(2, Operation.Initialize, new(Outcome.Unauthorized));
        Add(3, Operation.Initialize, new(Outcome.ProcessorUnavailable));
        Add(4, Operation.Initialize, new(DelayMs: 5000));
        Add(5, Operation.Initialize, new(Delivery: Delivery.DropReport));
        Add(6, Operation.Initialize, new(Delivery: Delivery.Duplicate));
        Add(7, Operation.Initialize, new(Delivery: Delivery.WrongGraphId));
        Add(8, Operation.Execute, new(Outcome.Failure), NodeB);
        Add(9, Operation.Execute, new(Outcome.InvalidConfiguration), NodeB);
        Add(10, Operation.Execute, new(Outcome.InvalidDynamicParameters), NodeB);
        Add(11, Operation.Execute, new(Outcome.Unauthorized), NodeB);
        Add(12, Operation.Execute, new(Outcome.ProcessorUnavailable), NodeB);
        Add(13, Operation.Execute, new(DelayMs: 5000), NodeB);
        Add(14, Operation.Execute, new(Delivery: Delivery.DropReport), NodeB);
        Add(15, Operation.Execute, new(Delivery: Delivery.Duplicate), NodeB);
        Add(16, Operation.Execute, new(Delivery: Delivery.WrongNodeId), NodeB);
        Add(17, Operation.Execute, new(Delivery: Delivery.WrongGraphId), NodeB);
        Add(18, Operation.Execute, new(Outcome.NotInitialized), NodeB);
        Add(19, Operation.Execute, new(Delivery: Delivery.DropCommand), NodeB);
        Add(20, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(21, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(21, Operation.Cancel, new(Outcome.Failure), NodeB);
        Add(22, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(22, Operation.Cancel, new(Delivery: Delivery.DropReport), NodeB);
        Add(23, Operation.Execute, new(DelayMs: 10000, AllowLateCompletion: true), NodeB);
        Add(24, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(24, Operation.Cancel, new(DelayMs: 5000), NodeB);
        Add(25, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(26, Operation.Query, new(Outcome.Empty));
        Add(26, Operation.RowCount, new(Outcome.Empty));
        Add(27, Operation.Query, new(Outcome.Failure));
        Add(27, Operation.RowCount, new(Outcome.Failure));
        Add(28, Operation.Query, new(Outcome.Unauthorized));
        Add(28, Operation.RowCount, new(Outcome.Unauthorized));
        Add(
    29,
    Operation.Query,
    new(
        Delivery: Delivery.DropReport,
        DelayMs: TimeoutScenarioDelayMs));

Add(
    29,
    Operation.RowCount,
    new(
        Delivery: Delivery.DropReport,
        DelayMs: TimeoutScenarioDelayMs));
	Add(30, Operation.Retry, new(Outcome.Failure));
        Add(31, Operation.Retry, new(Outcome.Unauthorized));
        Add(
    32,
    Operation.Retry,
    new(
        Delivery: Delivery.DropReport,
        DelayMs: TimeoutScenarioDelayMs));
	Add(33, Operation.Query, new(DelayMs: 5000));
        Add(33, Operation.RowCount, new(DelayMs: 5000));
        Add(34, Operation.Retry, new(DelayMs: 5000));
        Add(35, Operation.Execute, new(Outcome.Failure, Delivery.MissingError), NodeB);
        Add(36, Operation.Initialize, new(Delivery: Delivery.DropCommand));
        Add(37, Operation.Execute, new(DelayMs: 5000), NodeA);
        Add(37, Operation.Execute, new(DelayMs: 500), NodeB);
        Add(38, Operation.ChangeProcessor, new(Outcome.ProcessorUnavailable));
        Add(39, Operation.Dispose, new(Delivery: Delivery.DropCommand));
        Add(40, Operation.Cancel, new(Outcome.Unauthorized));
        Add(41, Operation.Initialize, new(Outcome.Failure, Delivery.Duplicate));
        Add(42, Operation.Execute, new(Outcome.Failure, Delivery.DropReport), NodeB);
        Add(43, Operation.Execute, new(Outcome.Failure, Delivery.Duplicate), NodeB);
        Add(44, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(44, Operation.Cancel, new(Outcome.Failure, Delivery.MissingError), NodeB);
        Add(45, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(45, Operation.Cancel, new(Delivery: Delivery.Duplicate), NodeB);
        Add(46, Operation.Query, new(Outcome.Failure, Delivery.MissingError));
        Add(46, Operation.RowCount, new(Outcome.Failure, Delivery.MissingError));
        Add(47, Operation.Query, new(Delivery: Delivery.MissingData));
        Add(47, Operation.RowCount, new(Delivery: Delivery.MissingData));
        Add(48, Operation.Query, new(Delivery: Delivery.WrongPortId));
        Add(48, Operation.RowCount, new(Delivery: Delivery.WrongPortId));
        Add(49, Operation.Retry, new(Outcome.Failure, Delivery.MissingError));
        Add(50, Operation.Retry, new(Delivery: Delivery.MissingData));
        Add(51, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(51, Operation.CancelExecution, new(Delivery: Delivery.DropCommand));
        Add(52, Operation.Execute, new(DelayMs: 10000), NodeB);
        Add(52, Operation.CancelExecution, new(Outcome.Unauthorized));
    }

private void Add(
    int number,
    Operation operation,
    SimulationRule rule,
    Guid? nodeId = null)
{
    Validate(operation, nodeId, rule);

    var graphId = ScenarioIds.ExecutorScenarioId(number);

    _rules.Add(
        (graphId, operation, nodeId),
        rule);
}
    private static void Validate(Operation operation, Guid? nodeId, SimulationRule rule)
    {
        bool nodeOperation = operation is Operation.Execute or Operation.Cancel or Operation.Query or Operation.RowCount;
        bool query = operation is Operation.Query or Operation.RowCount;
        bool replyWithData = query || operation == Operation.Retry;
        bool noReply = operation is Operation.Dispose or Operation.ChangeProcessor or Operation.CancelExecution;
        if (rule.DelayMs is < 0 or > 600000 ||
            (nodeId.HasValue && !nodeOperation) ||
            (rule.ExpectedUserId.HasValue && operation == Operation.CancelExecution) ||
            (rule.Delivery == Delivery.WrongNodeId && (!nodeOperation || rule.Outcome == Outcome.NotInitialized)) ||
            (rule.Delivery == Delivery.WrongPortId && !query) ||
            (rule.Delivery == Delivery.MissingData && (!replyWithData || rule.Outcome is not (Outcome.Success or Outcome.Empty))) ||
            (rule.Outcome == Outcome.Empty && operation is not (Operation.Query or Operation.RowCount)) ||
            (rule.Outcome == Outcome.NotInitialized && operation != Operation.Execute) ||
            (rule.AllowLateCompletion && (operation != Operation.Execute || rule.DelayMs == 0 || rule.Outcome == Outcome.NotInitialized)) ||
            (rule.Delivery == Delivery.MissingError && rule.Outcome is Outcome.Success or Outcome.Empty or Outcome.NotInitialized) ||
            (noReply && (rule.DelayMs != 0 || rule.Delivery is not (Delivery.Normal or Delivery.DropCommand))))
            throw new InvalidOperationException($"Unsupported scenario combination for {operation}: {rule}.");
    }

    private static string Required(IConfiguration section, string name) =>
        section[name] ?? throw new InvalidOperationException($"MockExecutor rule requires {name}.");

    private static T ParseEnum<T>(string value) where T : struct, Enum =>
        Enum.TryParse<T>(value, true, out var result) && Enum.IsDefined(result)
            ? result : throw new InvalidOperationException($"Invalid {typeof(T).Name}: {value}.");
}
