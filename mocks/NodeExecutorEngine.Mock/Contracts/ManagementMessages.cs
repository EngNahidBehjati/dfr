using Wolverine.Attributes;

namespace NodeExecutorEngine.Mock.Contracts;

[MessageIdentity("CancelExecutionCommand")]
public sealed record CancelExecutionCommand
{
    public required string ExecutionSource { get; init; }
    public Guid DataFlowId { get; init; }
    public Guid DataFlowExecutionId { get; init; }
}

[MessageIdentity("RetryExecutionCommand")]
public sealed record RetryExecutionCommand
{
    public required string ExecutionSource { get; init; }
    public required Guid DataFlowId { get; init; }
    public required Guid DataFlowExecutionId { get; init; }
    public required Guid UserId { get; init; }
    public required IReadOnlyCollection<ExecutionDynamicParameter> DynamicParameters { get; init; }
}

[MessageIdentity("RetryExecutionReport")]
public sealed record RetryExecutionReport
{
    public required Guid DataFlowExecutionId { get; init; }
    public Guid? NewDataFlowExecutionId { get; init; }
    public required bool IsSucceeded { get; init; }
    public string? ErrorMessage { get; init; }
}
