namespace DataFlowRunner.EndToEnd.Tests.Contracts;

internal sealed record NodeStateResponse
{
    public required Guid NodeId { get; init; }

    public required string ExecutionState { get; init; }

    public long? DurationMilliseconds { get; init; }
}

internal sealed record NodeStatesResponse
{
    public required IReadOnlyList<NodeStateResponse>
        NodeExecutionStates { get; init; }
}

internal sealed record ExecutionStatusResponse
{
    public required bool Failed { get; init; }

    public required string? Message { get; init; }
}

internal sealed record ExecutionStateResponse
{
    public required ExecutionStatusResponse
        ExecutionStatus { get; init; }

    public required IReadOnlyList<NodeStateResponse>
        NodeExecutionStates { get; init; }
}
