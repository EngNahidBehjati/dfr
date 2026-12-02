using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Simulation;

namespace NodeExecutorEngine.Mock.Handlers;

public sealed class QueryHandlers
{
    private static readonly IReadOnlyList<TableQueryReportColumn> Schema =
    [
        Column("id", ReportColumnType.Integer),
        Column("name", ReportColumnType.Text),
        Column("active", ReportColumnType.Boolean),
        Column("amount", ReportColumnType.Float),
        Column("date", ReportColumnType.Date),
        Column("time", ReportColumnType.Time),
        Column("timestamp", ReportColumnType.DateTime),
        Column("external_id", ReportColumnType.Guid),
        Column("binary_value", ReportColumnType.Binary)
    ];

    private static readonly IReadOnlyList<TableQueryReportRow> Rows =
    [
        new() { Cells = new Dictionary<string, object?>
        {
            ["id"] = 1, ["name"] = "Alpha", ["active"] = true, ["amount"] = 12.5,
            ["date"] = "2026-01-01", ["time"] = "09:30:00", ["timestamp"] = "2026-01-01T09:30:00Z",
            ["external_id"] = "a7000000-0000-4000-8000-000000000001", ["binary_value"] = new byte[] { 1, 2, 3 }
        } },
        new() { Cells = new Dictionary<string, object?>
        {
            ["id"] = 2, ["name"] = "Beta", ["active"] = false, ["amount"] = 0.0,
            ["date"] = "2026-02-01", ["time"] = "12:00:00", ["timestamp"] = "2026-02-01T12:00:00Z",
            ["external_id"] = "a7000000-0000-4000-8000-000000000002", ["binary_value"] = null
        } }
    ];

    private static TableQueryReportColumn Column(string name, ReportColumnType type) =>
        new() { Name = name, DisplayName = name, DataType = type };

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
        var rule = simulator.Rule(command.GraphExecutionId, Operation.Query, command.NodeId, command.UserId);
        if (!await ReplyDelivery.ShouldReplyAsync(rule, cancellationToken).ConfigureAwait(false)) return [];
        bool success = rule.Outcome is Outcome.Success or Outcome.Empty;
        var report = new ExecuteTableQueryReport
        {
            GraphExecutionId = ReplyDelivery.GraphId(command.GraphExecutionId, rule),
            NodeId = ReplyDelivery.NodeId(command.NodeId, rule),
            PortId = ReplyDelivery.PortId(command.OutputPortId, rule),
            IsSucceeded = success,
            TableSchema = success && command.IncludeSchema && rule.Delivery != Delivery.MissingData ? Schema : null,
            Rows = success && rule.Delivery != Delivery.MissingData ? (rule.Outcome == Outcome.Empty ? [] : Rows) : null,
            Error = ReplyDelivery.Error(rule, success)
        };
        return ReplyDelivery.Replies(report, rule);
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
        var rule = simulator.Rule(command.GraphExecutionId, Operation.RowCount, command.NodeId, command.UserId);
        if (!await ReplyDelivery.ShouldReplyAsync(rule, cancellationToken).ConfigureAwait(false)) return [];
        bool success = rule.Outcome is Outcome.Success or Outcome.Empty;
        var report = new CalculateRowCountReport
        {
            GraphExecutionId = ReplyDelivery.GraphId(command.GraphExecutionId, rule),
            NodeId = ReplyDelivery.NodeId(command.NodeId, rule),
            PortId = ReplyDelivery.PortId(command.OutputPortId, rule),
            IsSucceeded = success,
            RowCount = success && rule.Delivery != Delivery.MissingData ? (rule.Outcome == Outcome.Empty ? 0L : Rows.Count) : null,
            Error = ReplyDelivery.Error(rule, success)
        };
        return ReplyDelivery.Replies(report, rule);
    }
}

internal static class ReplyDelivery
{
    internal static async Task<bool> ShouldReplyAsync(SimulationRule rule, CancellationToken cancellationToken)
    {
        if (rule.Delivery == Delivery.DropCommand) return false;
        if (rule.DelayMs > 0)
            await Task.Delay(rule.DelayMs, cancellationToken).ConfigureAwait(false);
        return rule.Delivery != Delivery.DropReport;
    }

    internal static Guid GraphId(Guid id, SimulationRule rule) =>
        rule.Delivery == Delivery.WrongGraphId ? ReportDelivery.WrongGraph : id;

    internal static Guid NodeId(Guid id, SimulationRule rule) =>
        rule.Delivery == Delivery.WrongNodeId ? ReportDelivery.WrongNode : id;

    internal static Guid PortId(Guid id, SimulationRule rule) =>
        rule.Delivery == Delivery.WrongPortId
            ? Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff3") : id;

    internal static GraphExecutionError? Error(SimulationRule rule, bool success) =>
        success || rule.Delivery == Delivery.MissingError ? null : SimulatedErrors.For(rule.Outcome, rule);

    // Wolverine recognizes a matching cascading type as the requested reply and sets IsResponse.
    internal static IEnumerable<object> Replies(object response, SimulationRule rule) =>
        rule.Delivery == Delivery.Duplicate ? new[] { response, response } : new[] { response };
}
