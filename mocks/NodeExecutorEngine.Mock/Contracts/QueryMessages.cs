using Wolverine.Attributes;

namespace NodeExecutorEngine.Mock.Contracts;

[MessageIdentity("CalculateRowCountCommand")]
public sealed record CalculateRowCountCommand
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid UserId { get; init; }
    public required Guid NodeId { get; init; }
    public required Guid OutputPortId { get; init; }
    public required IReadOnlyDictionary<string, string> ODataQuery { get; init; }
}

[MessageIdentity("ExecuteTableQueryCommand")]
public sealed record ExecuteTableQueryCommand
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid UserId { get; init; }
    public required Guid NodeId { get; init; }
    public required Guid OutputPortId { get; init; }
    public required bool IncludeSchema { get; init; }
    public required IReadOnlyDictionary<string, string> ODataQuery { get; init; }
}

[MessageIdentity("CalculateRowCountReport")]
public sealed record CalculateRowCountReport
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid NodeId { get; init; }
    public required Guid PortId { get; init; }
    public required long? RowCount { get; init; }
    public required bool IsSucceeded { get; init; }
    public GraphExecutionError? Error { get; init; }
}

[MessageIdentity("ExecuteTableQueryReport")]
public sealed record ExecuteTableQueryReport
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid NodeId { get; init; }
    public required Guid PortId { get; init; }
    public required IReadOnlyList<TableQueryReportColumn>? TableSchema { get; init; }
    public required IReadOnlyList<TableQueryReportRow>? Rows { get; init; }
    public required bool IsSucceeded { get; init; }
    public GraphExecutionError? Error { get; init; }
}

public enum ReportColumnType
{
    Float = 0, Integer = 1, Text = 2, Date = 3, Time = 4,
    DateTime = 5, Boolean = 6, Guid = 7, Binary = 8
}

public sealed record TableQueryReportColumn
{
    public required string Name { get; init; }
    public required string DisplayName { get; init; }
    public required ReportColumnType DataType { get; init; }
}

public sealed record TableQueryReportRow
{
    public required IReadOnlyDictionary<string, object?> Cells { get; init; }
}
