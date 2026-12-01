namespace DataFlowBuilder.Mock.Contracts;

internal sealed record TopologyResponse(
    long Version,
    TopologyDto Topology);

internal sealed record TopologyDto(
    IReadOnlyList<NodeDto> Plugins,
    IReadOnlyList<EdgeDto> Links,
    ProcessorInfoDto DataDestination,
    ExecutionSettingsDto ExecutionSettings);

internal sealed record NodeDto(
    Guid Id,
    string Type,
    IReadOnlyList<PortDto> Ports,
    long Version);

internal sealed record PortDto(
    Guid Id,
    string Type);

internal sealed record EdgeDto(
    Guid Id,
    Guid From,
    Guid To,
    Guid FromPlugin,
    Guid ToPlugin);

internal sealed record ProcessorInfoDto(
    string Type,
    Guid? ProcessorId);

internal sealed record ExecutionSettingsDto(
    string Type,
    Guid? ExecutorId);
