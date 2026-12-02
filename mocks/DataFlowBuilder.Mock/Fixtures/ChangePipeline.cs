using System.Globalization;
using System.Text.Json;
using DataFlowBuilder.Mock.Contracts;

namespace DataFlowBuilder.Mock.Fixtures;

internal static class ChangePipeline
{
    internal static readonly Guid PipelineId = Id(1);

    internal static readonly Guid NodeAId = Id(11);
    internal static readonly Guid NodeBId = Id(12);
    internal static readonly Guid NodeCId = Id(13);

    internal static PipelineFixture Create()
    {
        var nodeA = new NodeDto(
            NodeAId,
            "Default",
            [new PortDto(Id(101), "Out")],
            1);

        var nodeB = new NodeDto(
            NodeBId,
            "Default",
            [
                new PortDto(Id(102), "In"),
                new PortDto(Id(103), "Out")
            ],
            1);

        var nodeC = new NodeDto(
            NodeCId,
            "Default",
            [new PortDto(Id(104), "In")],
            1);

        var topologyV1 = new TopologyDto(
            Plugins: [nodeA, nodeB, nodeC],

            Links:
            [
                new EdgeDto(
                    Id(201),
                    Id(101),
                    Id(102),
                    NodeAId,
                    NodeBId),

                new EdgeDto(
                    Id(202),
                    Id(103),
                    Id(104),
                    NodeBId,
                    NodeCId)
            ],

            DataDestination: new ProcessorInfoDto(
                "PROCESSOR_LIST",
                Id(301)),

            ExecutionSettings: new ExecutionSettingsDto(
                "PIPELINE_EXECUTOR",
                null));

        var updatedNodeA = nodeA with
        {
            Version = 2
        };

        var topologyV2 = topologyV1 with
        {
            Plugins = [updatedNodeA, nodeC],

            Links =
            [
                new EdgeDto(
                    Id(203),
                    Id(101),
                    Id(104),
                    NodeAId,
                    NodeCId)
            ]
        };

        var configurations = new NodeConfigResponse[]
        {
            CreateConfiguration(nodeA, 100),
            CreateConfiguration(nodeB, 200),
            CreateConfiguration(nodeC, 300),
            CreateConfiguration(updatedNodeA, 500)
        };

        var variables = new Dictionary<
            Guid,
            IReadOnlyList<DynamicParameterDefinition>>
        {
            [NodeAId] =
            [
                new DynamicParameterDefinition(
                    Id(401).ToString(),
                    "row_limit",
                    false,
                    "INTEGER",
                    false,
                    500)
            ]
        };

        return new PipelineFixture(
            PipelineId,
            [
                new TopologyResponse(1, topologyV1),
                new TopologyResponse(2, topologyV2)
            ],
            configurations,
            variables);
    }

    private static NodeConfigResponse CreateConfiguration(
        NodeDto node,
        int limit)
    {
        return new NodeConfigResponse(
            node.Id,
            node.Version.ToString(
                CultureInfo.InvariantCulture),
            JsonSerializer.SerializeToElement(new
            {
                PluginId = node.Id,
                Content = new
                {
                    limit
                }
            }));
    }

    private static Guid Id(int number)
    {
        return Guid.Parse(
            FormattableString.Invariant(
                $"a4000000-0000-4000-8000-{number:D12}"));
    }
}
