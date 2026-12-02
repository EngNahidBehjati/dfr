using Dfr.MockData;
using System.Globalization;
using System.Text.Json;
using DataFlowBuilder.Mock.Contracts;

namespace DataFlowBuilder.Mock.Fixtures;

internal static class ComplexPipeline
{
	internal static readonly Guid PipelineId =
    ScenarioIds.ComplexPipelineId;

internal static readonly Guid NodeAId =
    ScenarioIds.ComplexPipelineNodeAId;

internal static readonly Guid NodeBId =
    ScenarioIds.ComplexPipelineNodeBId;

    internal static readonly Guid RootNodeId = Id(11);
    internal static readonly Guid ChildNodeId = Id(13);
    internal static readonly Guid JoinNodeId = Id(15);
    internal static readonly Guid DestinationNodeId = Id(16);

    internal static PipelineFixture Create()
    {
        var root = new NodeDto(
            RootNodeId,
            "Default",
            [Out(101), Out(102)],
            99);

        var nodeA = new NodeDto(
            NodeAId,
            "Default",
            [In(103), Out(104), Out(105)],
            100);

        var child = new NodeDto(
            ChildNodeId,
            "Default",
            [In(106), Out(107)],
            101);

        var nodeB = new NodeDto(
            NodeBId,
            "Default",
            [In(108), Out(109)],
            102);

        var join = new NodeDto(
            JoinNodeId,
            "Default",
            [In(110), In(111), In(112)],
            103);

        var topologyV1 = new TopologyDto(
            Plugins: [root, nodeA, child, nodeB, join],
            Links:
            [
                Edge(201, 101, 103, RootNodeId, NodeAId),
                Edge(202, 102, 108, RootNodeId, NodeBId),
                Edge(203, 104, 106, NodeAId, ChildNodeId),
                Edge(204, 105, 110, NodeAId, JoinNodeId),
                Edge(205, 107, 111, ChildNodeId, JoinNodeId),
                Edge(206, 109, 112, NodeBId, JoinNodeId)
            ],
            DataDestination: new ProcessorInfoDto(
                "PROCESSOR_LIST",
                Id(301)),
            ExecutionSettings: new ExecutionSettingsDto(
                "PIPELINE_EXECUTOR",
                null));

        // Version 2 adds a downstream destination node.

        var updatedJoin = join with
        {
            Ports = [.. join.Ports, Out(113)],
            Version = 104
        };

        var destination = new NodeDto(
            DestinationNodeId,
            "Default",
            [In(114)],
            105);

        var topologyV2 = topologyV1 with
        {
            Plugins =
            [
                root,
                nodeA,
                child,
                nodeB,
                updatedJoin,
                destination
            ],

            Links =
            [
                .. topologyV1.Links,
                Edge(207, 113, 114, JoinNodeId, DestinationNodeId)
            ],

            ExecutionSettings = new ExecutionSettingsDto(
                "EXECUTORS_LIST",
                Id(302))
        };

        var configurations = topologyV1.Plugins
            .Select(CreateConfiguration)
            .ToList();

        configurations.Add(
            CreateConfiguration(updatedJoin));

        configurations.Add(
            CreateConfiguration(destination));

        // Independent configuration revision.

        configurations.Add(
            new NodeConfigResponse(
                NodeAId,
                "200",
                JsonSerializer.SerializeToElement(new
                {
                    Content = new
                    {
                        limit = 500,
                        threshold = 12.5,
                        enabled = true,
                        columns = new[] { "id", "name" },
                        description = (string?)null,
                        connection = new
                        {
                            database = "sample"
                        }
                    }
                })));

        return new PipelineFixture(
            PipelineId,
            [
                new TopologyResponse(1, topologyV1),
                new TopologyResponse(2, topologyV2)
            ],
            configurations,
            new Dictionary<
                Guid,
                IReadOnlyList<DynamicParameterDefinition>>());
    }

    private static NodeConfigResponse CreateConfiguration(
        NodeDto node)
    {
        return new NodeConfigResponse(
            node.Id,
            node.Version.ToString(CultureInfo.InvariantCulture),
            JsonSerializer.SerializeToElement(new
            {
                PluginTitle = "Mock Plugin",
                PluginId = node.Id,
                Content = new
                {
                    enabled = true
                }
            }));
    }

private static Guid Id(int number)
{
    return ScenarioIds.ComplexId(number);
}
    private static PortDto In(int number)
    {
        return new PortDto(Id(number), "In");
    }

    private static PortDto Out(int number)
    {
        return new PortDto(Id(number), "Out");
    }

    private static EdgeDto Edge(
        int edgeNumber,
        int sourcePortNumber,
        int destinationPortNumber,
        Guid sourceNodeId,
        Guid destinationNodeId)
    {
        return new EdgeDto(
            Id(edgeNumber),
            Id(sourcePortNumber),
            Id(destinationPortNumber),
            sourceNodeId,
            destinationNodeId);
    }
}
