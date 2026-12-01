using DataFlowBuilder.Mock.Contracts;

namespace DataFlowBuilder.Mock.Fixtures;

internal static class SamplePipeline
{
    internal static readonly Guid Id =
        new("10000000-0000-4000-8000-000000000001");

    internal const long Version = 1;

    private static readonly Guid SourceNodeId =
        new("20000000-0000-4000-8000-000000000001");

    private static readonly Guid DestinationNodeId =
        new("20000000-0000-4000-8000-000000000002");

    private static readonly Guid SourcePortId =
        new("30000000-0000-4000-8000-000000000001");

    private static readonly Guid DestinationPortId =
        new("30000000-0000-4000-8000-000000000002");

    private static readonly Guid EdgeId =
        new("40000000-0000-4000-8000-000000000001");

    private static readonly Guid ProcessorId =
        new("50000000-0000-4000-8000-000000000001");

    internal static TopologyResponse Response { get; } =
        new(
            Version,
            new TopologyDto(
                Plugins:
                [
                    new NodeDto(
                        SourceNodeId,
                        "Default",
                        [
                            new PortDto(SourcePortId, "Out")
                        ],
                        Version: 10),

                    new NodeDto(
                        DestinationNodeId,
                        "Default",
                        [
                            new PortDto(DestinationPortId, "In")
                        ],
                        Version: 20)
                ],
                Links:
                [
                    new EdgeDto(
                        EdgeId,
                        SourcePortId,
                        DestinationPortId,
                        SourceNodeId,
                        DestinationNodeId)
                ],
                DataDestination:
                    new ProcessorInfoDto(
                        "PROCESSOR_LIST",
                        ProcessorId),
                ExecutionSettings:
                    new ExecutionSettingsDto(
                        "PIPELINE_EXECUTOR",
                        null)));
}
