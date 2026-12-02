using Wolverine.Attributes;

namespace NodeExecutorEngine.Mock.Contracts;

[MessageIdentity("InitializeDataFlowExecutionCommand")]
public sealed record InitializeDataFlowExecutionCommand
{
    public required Guid GraphExecutionId { get; init; }

    public required Guid UserId { get; init; }

    public required Guid DataFlowId { get; init; }

    public required ProcessorInfo ProcessorInfo { get; init; }
}
