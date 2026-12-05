using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace DataFlowRunner.EndToEnd.Tests.Fixtures;

internal sealed class ComplexGraphFixture
{
    public Guid ExecutionId { get; } = Guid.NewGuid();

    public long Version { get; } = 1;

    public Guid ProcessorId { get; } = Guid.NewGuid();

    public IReadOnlyDictionary<string, Guid> NodeIds { get; }

    public JsonElement TopologyResponse { get; }

    public JsonElement ConfigsResponse { get; }

    public JsonElement DynamicParametersResponse { get; }

    public JsonElement RunRequest { get; }

    public ComplexGraphFixture()
    {
        var definitions = new[]
        {
            (Name: "A", Operation: "LoadOrders", Inputs: 0, Outputs: 1),
            (Name: "B", Operation: "LoadCosts", Inputs: 0, Outputs: 1),
            (Name: "C", Operation: "FilterOrders", Inputs: 1, Outputs: 1),
            (Name: "D", Operation: "AggregateCosts", Inputs: 1, Outputs: 1),
            (Name: "E", Operation: "CalculateRevenue", Inputs: 1, Outputs: 1),
            (Name: "F", Operation: "CalculateDiscounts", Inputs: 1, Outputs: 1),
            (Name: "G", Operation: "CalculateNetRevenue", Inputs: 2, Outputs: 1),
            (Name: "H", Operation: "CalculateProfit", Inputs: 2, Outputs: 1),
            (Name: "I", Operation: "GenerateReport", Inputs: 1, Outputs: 0),
            (Name: "J", Operation: "ExportResults", Inputs: 1, Outputs: 0)
        };

        NodeIds = definitions.ToDictionary(
            node => node.Name,
            _ => Guid.NewGuid());

        var ports = new Dictionary<(string Node, string Port), Guid>();

        var nodes = definitions.Select((node, index) =>
        {
            var nodePorts = new List<object>();

            for (int i = 1; i <= node.Inputs; i++)
            {
                Guid id = Guid.NewGuid();

                ports.Add((node.Name, $"IN{i}"), id);

                nodePorts.Add(new { id, type = "In" });
            }

            for (int i = 1; i <= node.Outputs; i++)
            {
                Guid id = Guid.NewGuid();

                ports.Add((node.Name, $"OUT{i}"), id);

                nodePorts.Add(new { id, type = "Out" });
            }

            return new
            {
                id = NodeIds[node.Name],
                type = "Default",
                version = 100L + index,
                ports = nodePorts
            };
        }).ToArray();

        object Link(
            string source,
            string destination,
            string destinationPort = "IN1")
        {
            return new
            {
                id = Guid.NewGuid(),
                from = ports[(source, "OUT1")],
                to = ports[(destination, destinationPort)],
                fromPlugin = NodeIds[source],
                toPlugin = NodeIds[destination]
            };
        }

        var links = new[]
        {
            Link("A", "C"),
            Link("B", "D"),
            Link("C", "E"),
            Link("C", "F"),
            Link("E", "G"),
            Link("F", "G", "IN2"),
            Link("G", "H"),
            Link("D", "H", "IN2"),
            Link("H", "I"),
            Link("H", "J")
        };

        TopologyResponse = JsonSerializer.SerializeToElement(new
        {
            version = Version,

            topology = new
            {
                plugins = nodes,
                links,

                dataDestination = new
                {
                    type = "PROCESSOR_LIST",
                    processorId = ProcessorId
                },

                executionSettings = new
                {
                    type = "PIPELINE_EXECUTOR",
                    executorId = (Guid?)null
                }
            }
        });

        ConfigsResponse = JsonSerializer.SerializeToElement(new
        {
            exeConfigList = definitions.Select((node, index) => new
            {
                pluginId = NodeIds[node.Name],
                version = (100L + index).ToString(),

                pluginExeJson = new
                {
                    operation = node.Operation
                }
            }).ToArray()
        });

        DynamicParametersResponse =
            JsonSerializer.SerializeToElement(new
            {
                pluginVariablesMap = Array.Empty<object>()
            });

        RunRequest = JsonSerializer.SerializeToElement(new
        {
            dynamicParameters = Array.Empty<object>()
        });
    }
}
