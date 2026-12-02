using DataFlowBuilder.Mock.Contracts;

namespace DataFlowBuilder.Mock.Fixtures;

internal sealed class PipelineFixture
{
    private readonly Dictionary<long, TopologyResponse> _topologies;

    private readonly Dictionary<Guid, NodeConfigResponse[]> _configurations;

    private readonly IReadOnlyDictionary<
        Guid,
        IReadOnlyList<DynamicParameterDefinition>> _variables;

    private readonly HashSet<Guid> _currentNodeIds;

    internal Guid Id { get; }

    internal TopologyResponse CurrentTopology { get; }

    internal PipelineFixture(
        Guid id,
        IEnumerable<TopologyResponse> topologies,
        IEnumerable<NodeConfigResponse> configurations,
        IReadOnlyDictionary<
            Guid,
            IReadOnlyList<DynamicParameterDefinition>> variables)
    {
        Id = id;

        _topologies = topologies.ToDictionary(
            topology => topology.Version);

        if (_topologies.Count == 0)
        {
            throw new InvalidOperationException(
                $"Pipeline {id} must have at least one topology.");
        }

        CurrentTopology = _topologies.Values
            .MaxBy(topology => topology.Version)!;

        _configurations = configurations
            .GroupBy(configuration => configuration.PluginId)
            .ToDictionary(
                group => group.Key,
                group => group.ToArray());

        _variables = variables;

        _currentNodeIds = CurrentTopology.Topology.Plugins
            .Select(node => node.Id)
            .ToHashSet();

        ValidateFixture();
    }

    internal TopologyResponse? GetTopology(long? version)
    {
        return version is null
            ? CurrentTopology
            : _topologies.GetValueOrDefault(version.Value);
    }

    internal NodeConfigResponse? GetConfiguration(
        Guid nodeId,
        string? version)
    {
        if (!_configurations.TryGetValue(nodeId, out var history))
        {
            return null;
        }

        return version is null
            ? history[^1]
            : history.FirstOrDefault(
                configuration => configuration.Version == version);
    }

    internal IReadOnlyList<DynamicParameterDefinition>? GetVariables(
        Guid nodeId)
    {
        if (!_currentNodeIds.Contains(nodeId))
        {
            return null;
        }

        return _variables.GetValueOrDefault(nodeId)
            ?? Array.Empty<DynamicParameterDefinition>();
    }

    internal bool HasNodeConfiguration(Guid nodeId)
    {
        return _configurations.ContainsKey(nodeId);
    }

    private void ValidateFixture()
    {
        foreach (var response in _topologies.Values)
        {
            ValidateTopology(response.Topology);

            foreach (var node in response.Topology.Plugins)
            {
                if (!_configurations.ContainsKey(node.Id))
                {
                    throw new InvalidOperationException(
                        $"Configuration is missing for node {node.Id}.");
                }
            }
        }

        foreach (var history in _configurations.Values)
        {
            var distinctVersions = history
                .Select(configuration => configuration.Version)
                .Distinct(StringComparer.Ordinal)
                .Count();

            if (distinctVersions != history.Length)
            {
                throw new InvalidOperationException(
                    $"Duplicate configuration version for node " +
                    $"{history[0].PluginId}.");
            }
        }

        foreach (var nodeId in _variables.Keys)
        {
            if (!_currentNodeIds.Contains(nodeId))
            {
                throw new InvalidOperationException(
                    $"Dynamic parameters reference unknown node {nodeId}.");
            }
        }
    }

    private static void ValidateTopology(TopologyDto topology)
    {
        var nodes = topology.Plugins.ToDictionary(
            node => node.Id);

        var portIds = new HashSet<Guid>();

        foreach (var node in nodes.Values)
        {
            foreach (var port in node.Ports)
            {
                if (!portIds.Add(port.Id))
                {
                    throw new InvalidOperationException(
                        $"Duplicate port id {port.Id}.");
                }
            }
        }

        var edgeIds = new HashSet<Guid>();

        foreach (var edge in topology.Links)
        {
            if (!edgeIds.Add(edge.Id))
            {
                throw new InvalidOperationException(
                    $"Duplicate edge id {edge.Id}.");
            }

            if (!nodes.TryGetValue(edge.FromPlugin, out var source) ||
                !nodes.TryGetValue(edge.ToPlugin, out var destination))
            {
                throw new InvalidOperationException(
                    $"Edge {edge.Id} references an unknown node.");
            }

            if (!source.Ports.Any(
                    port => port.Id == edge.From && port.Type == "Out") ||
                !destination.Ports.Any(
                    port => port.Id == edge.To && port.Type == "In"))
            {
                throw new InvalidOperationException(
                    $"Edge {edge.Id} references an invalid port.");
            }
        }
    }
    
}
