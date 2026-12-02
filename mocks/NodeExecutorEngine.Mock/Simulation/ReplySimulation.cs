using NodeExecutorEngine.Mock.Contracts;

namespace NodeExecutorEngine.Mock.Simulation;

internal static class ReplySimulation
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
        new()
        {
            Cells = new Dictionary<string, object?>
            {
                ["id"] = 1,
                ["name"] = "Alpha",
                ["active"] = true,
                ["amount"] = 12.5,
                ["date"] = "2026-01-01",
                ["time"] = "09:30:00",
                ["timestamp"] = "2026-01-01T09:30:00Z",
                ["external_id"] =
                    "a7000000-0000-4000-8000-000000000001",
                ["binary_value"] = new byte[] { 1, 2, 3 }
            }
        },
        new()
        {
            Cells = new Dictionary<string, object?>
            {
                ["id"] = 2,
                ["name"] = "Beta",
                ["active"] = false,
                ["amount"] = 0.0,
                ["date"] = "2026-02-01",
                ["time"] = "12:00:00",
                ["timestamp"] = "2026-02-01T12:00:00Z",
                ["external_id"] =
                    "a7000000-0000-4000-8000-000000000002",
                ["binary_value"] = null
            }
        }
    ];

    internal static ExecuteTableQueryReport Create(
        ExecuteTableQueryCommand command,
        SimulationRule rule)
    {
        var success =
            rule.Outcome is Outcome.Success or Outcome.Empty;

        var includeData =
            success &&
            rule.Delivery != Delivery.MissingData;

        return new ExecuteTableQueryReport
        {
            GraphExecutionId = ReportFaults.GraphId(
                command.GraphExecutionId,
                rule),

            NodeId = ReportFaults.NodeId(
                command.NodeId,
                rule),

            PortId = ReportFaults.PortId(
                command.OutputPortId,
                rule),

            IsSucceeded = success,

            TableSchema = includeData && command.IncludeSchema
                ? Schema
                : null,

            Rows = includeData
                ? rule.Outcome == Outcome.Empty
                    ? []
                    : Rows
                : null,

            Error = CreateError(rule, success)
        };
    }

    internal static CalculateRowCountReport Create(
        CalculateRowCountCommand command,
        SimulationRule rule)
    {
        var success =
            rule.Outcome is Outcome.Success or Outcome.Empty;

        var includeData =
            success &&
            rule.Delivery != Delivery.MissingData;

        return new CalculateRowCountReport
        {
            GraphExecutionId = ReportFaults.GraphId(
                command.GraphExecutionId,
                rule),

            NodeId = ReportFaults.NodeId(
                command.NodeId,
                rule),

            PortId = ReportFaults.PortId(
                command.OutputPortId,
                rule),

            IsSucceeded = success,

            RowCount = includeData
                ? rule.Outcome == Outcome.Empty
                    ? 0L
                    : Rows.Count
                : null,

            Error = CreateError(rule, success)
        };
    }

    internal static RetryExecutionReport Create(
        RetryExecutionCommand command,
        SimulationRule rule)
    {
        var success = rule.Outcome == Outcome.Success;

        return new RetryExecutionReport
        {
            DataFlowExecutionId = ReportFaults.GraphId(
                command.DataFlowExecutionId,
                rule),

            NewDataFlowExecutionId =
                success &&
                rule.Delivery != Delivery.MissingData
                    ? Guid.NewGuid()
                    : null,

            IsSucceeded = success,

            ErrorMessage = CreateError(
                rule,
                success)?.ErrorMessage
        };
    }

    private static GraphExecutionError? CreateError(
        SimulationRule rule,
        bool success)
    {
        return success ||
               rule.Delivery == Delivery.MissingError
            ? null
            : SimulatedErrors.For(rule.Outcome, rule);
    }

    private static TableQueryReportColumn Column(
        string name,
        ReportColumnType type)
    {
        return new TableQueryReportColumn
        {
            Name = name,
            DisplayName = name,
            DataType = type
        };
    }
}
