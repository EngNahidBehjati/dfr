namespace NodeExecutorEngine.Mock.Contracts;

public sealed record ProcessorInfo
{
    public required string ProcessorType { get; init; }

    public Guid? ProcessorId { get; init; }
}
