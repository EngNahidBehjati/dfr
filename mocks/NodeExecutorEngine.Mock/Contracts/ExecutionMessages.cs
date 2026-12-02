using Wolverine.Attributes;

namespace NodeExecutorEngine.Mock.Contracts;

[MessageIdentity("ExecuteNodeCommand")]
public sealed record ExecuteNodeCommand
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid UserId { get; init; }
    public required Guid NodeId { get; init; }
    public required string Config { get; init; }
    public required IReadOnlyCollection<NodeInputPortToUpstreamPorts>? PortConnections { get; init; }
    public required IReadOnlyCollection<ExecutionDynamicParameter> DynamicParameters { get; init; }
}

public sealed record NodeInputPortToUpstreamPorts
{
    public required Guid InputPort { get; init; }
    public required List<Guid> UpstreamPorts { get; init; }
}

public sealed record ExecutionDynamicParameter
{
    public required string Name { get; init; }
    public required object? Value { get; init; }
}

[MessageIdentity("CancelNodeCommand")]
public sealed record CancelNodeCommand
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid UserId { get; init; }
    public required Guid NodeId { get; init; }
}

[MessageIdentity("DisposeDataFlowExecutionCommand")]
public sealed record DisposeDataFlowExecutionCommand
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid UserId { get; init; }
}

[MessageIdentity("ChangeDataFlowProcessorCommand")]
public sealed record ChangeDataFlowProcessorCommand
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid UserId { get; init; }
    public required ProcessorInfo ProcessorInfo { get; init; }
}

[MessageIdentity("NodeExecutionSucceededReport")]
public sealed record NodeExecutionSucceededReport
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid NodeId { get; init; }
}

[MessageIdentity("NodeExecutionFailedReport")]
public sealed record NodeExecutionFailedReport
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid NodeId { get; init; }
    public required GraphExecutionError Error { get; init; }
}

[MessageIdentity("NodeExecutionCanceledReport")]
public sealed record NodeExecutionCanceledReport
{
    public required Guid GraphExecutionId { get; init; }
    public required Guid NodeId { get; init; }
    public required bool IsSucceeded { get; init; }
    public GraphExecutionError? Error { get; init; }
}

[MessageIdentity("GraphInitializationNotRequestedReport")]
public sealed record GraphInitializationNotRequestedReport
{
    public required Guid GraphExecutionId { get; init; }
}
