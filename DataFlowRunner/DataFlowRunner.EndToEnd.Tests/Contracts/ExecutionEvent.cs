using System.Text.Json;

namespace DataFlowRunner.EndToEnd.Tests.Contracts;

internal sealed record ExecutionEvent
{
    public required long Sequence { get; init; }

    public required string EventType { get; init; }

    public required Guid GraphExecutionId { get; init; }

    public required Guid? NodeId { get; init; }

    public required string MessageType { get; init; }

    public required JsonElement Payload { get; init; }
}
