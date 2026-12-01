using DataFlowBuilder.Mock.Contracts;
using System.Globalization;
using System.Text.Json;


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

	    private static readonly JsonElement EmptyConfig =
        JsonSerializer.SerializeToElement(
            new Dictionary<string, object>());

    private static readonly JsonElement SourceNodeConfig =
        JsonSerializer.Deserialize<JsonElement>(
            """
            {
              "$type": "MicroService.DIP.ScenarioDesignerContract.DataContracts.PluginCommand, ETLEngineContract",
              "PluginTitle": "اجرای کد دستوری SQL",
              "PluginLabel": "اجرای کد دستوری SQL",
              "PluginId": "20e64905-49e1-11f0-b432-08002744de90",
              "Content": {
                "variable": "4"
              }
            }
            """);

    internal static IReadOnlyDictionary<Guid, NodeConfigResponse>
        NodeConfigs { get; } =
            Response.Topology.Plugins.ToDictionary(
                node => node.Id,
                node => new NodeConfigResponse(
                    node.Id,
                    node.Version.ToString(
                        CultureInfo.InvariantCulture),
                    node.Id == SourceNodeId
                        ? SourceNodeConfig
                        : EmptyConfig));


private static readonly IReadOnlyList<DynamicParameterDefinition>
    DestinationVariables =
    [
        new DynamicParameterDefinition(
            Id: "60000000-0000-4000-8000-000000000001",
            Name: "minimum_age",
            Required: true,
            DataType: "INTEGER",
            IsList: false,
            DefaultValue: null),

        new DynamicParameterDefinition(
            Id: "60000000-0000-4000-8000-000000000002",
            Name: "countries",
            Required: false,
            DataType: "TEXT",
            IsList: true,
            DefaultValue: new[] { "Germany", "France" })
    ];

internal static IReadOnlyDictionary<Guid, NodeVariablesDto>
    NodeVariables { get; } =
        Response.Topology.Plugins.ToDictionary(
            node => node.Id,
            node => new NodeVariablesDto(
                node.Id,
                node.Id == DestinationNodeId
                    ? DestinationVariables
                    : Array.Empty<DynamicParameterDefinition>()));

}
