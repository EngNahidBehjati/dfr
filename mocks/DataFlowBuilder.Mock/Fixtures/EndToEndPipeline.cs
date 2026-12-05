using System.Globalization;
using System.Text.Json;
using DataFlowBuilder.Mock.Contracts;

namespace DataFlowBuilder.Mock.Fixtures;

internal static class EndToEndPipeline
{
    internal static readonly Guid PipelineId = Id(1);

    internal static readonly Guid NodeAId = Id(11);
    internal static readonly Guid NodeBId = Id(12);
    internal static readonly Guid NodeCId = Id(13);
    internal static readonly Guid NodeDId = Id(14);
    internal static readonly Guid NodeEId = Id(15);
    internal static readonly Guid NodeFId = Id(16);
    internal static readonly Guid NodeGId = Id(17);
    internal static readonly Guid NodeHId = Id(18);
    internal static readonly Guid NodeIId = Id(19);
    internal static readonly Guid NodeJId = Id(20);

    internal static PipelineFixture Create()
    {
        var nodeA = new NodeDto(
            NodeAId,
            "Default",
            [Out(101)],
            100);

        var nodeB = new NodeDto(
            NodeBId,
            "Default",
            [Out(102)],
            101);

        var nodeC = new NodeDto(
            NodeCId,
            "Default",
            [In(103), Out(104)],
            102);

        var nodeD = new NodeDto(
            NodeDId,
            "Default",
            [In(105), Out(106)],
            103);

        var nodeE = new NodeDto(
            NodeEId,
            "Default",
            [In(107), Out(108)],
            104);

        var nodeF = new NodeDto(
            NodeFId,
            "Default",
            [In(109), Out(110)],
            105);

        var nodeG = new NodeDto(
            NodeGId,
            "Default",
            [In(111), In(112), Out(113)],
            106);

        var nodeH = new NodeDto(
            NodeHId,
            "Default",
            [In(114), In(115), Out(116)],
            107);

        var nodeI = new NodeDto(
            NodeIId,
            "Default",
            [In(117)],
            108);

        var nodeJ = new NodeDto(
            NodeJId,
            "Default",
            [In(118)],
            109);

        var topology = new TopologyDto(
            Plugins:
            [
                nodeA,
                nodeB,
                nodeC,
                nodeD,
                nodeE,
                nodeF,
                nodeG,
                nodeH,
                nodeI,
                nodeJ
            ],

            Links:
            [
                Edge(201, 101, 103, NodeAId, NodeCId),
                Edge(202, 102, 105, NodeBId, NodeDId),

                Edge(203, 104, 107, NodeCId, NodeEId),
                Edge(204, 104, 109, NodeCId, NodeFId),

                Edge(205, 108, 111, NodeEId, NodeGId),
                Edge(206, 110, 112, NodeFId, NodeGId),

                Edge(207, 113, 114, NodeGId, NodeHId),
                Edge(208, 106, 115, NodeDId, NodeHId),

                Edge(209, 116, 117, NodeHId, NodeIId),
                Edge(210, 116, 118, NodeHId, NodeJId)
            ],

            DataDestination: new ProcessorInfoDto(
                "PROCESSOR_LIST",
                Id(301)),

            ExecutionSettings: new ExecutionSettingsDto(
                "PIPELINE_EXECUTOR",
                null));

        NodeConfigResponse[] configurations =
        [
            Configuration(nodeA, "LoadOrders"),
            Configuration(nodeB, "LoadCosts"),
            Configuration(nodeC, "FilterOrders"),
            Configuration(nodeD, "AggregateCosts"),
            Configuration(nodeE, "CalculateRevenue"),
            Configuration(nodeF, "CalculateDiscounts"),
            Configuration(nodeG, "CalculateNetRevenue"),
            Configuration(nodeH, "CalculateProfit"),
            Configuration(nodeI, "GenerateReport"),
            Configuration(nodeJ, "ExportResults")
        ];

        return new PipelineFixture(
            PipelineId,

            [new TopologyResponse(1, topology)],

            configurations,

            new Dictionary<
                Guid,
                IReadOnlyList<DynamicParameterDefinition>>());
    }

    private static NodeConfigResponse Configuration(
        NodeDto node,
        string operation)
    {
        return new NodeConfigResponse(
            node.Id,
            node.Version.ToString(CultureInfo.InvariantCulture),
            JsonSerializer.SerializeToElement(new
            {
                operation
            }));
    }

    private static Guid Id(int number)
    {
        return Guid.Parse(
            FormattableString.Invariant(
                $"e2e00000-0000-4000-8000-{number:D12}"));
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
