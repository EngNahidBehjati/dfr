using System.Text.Json.Serialization;

namespace DataFlowBuilder.Mock.Contracts;

internal sealed record DynamicParametersRequest(
    IReadOnlyList<Guid>? PluginIdList);

internal sealed record DynamicParametersResponse(
    IReadOnlyList<NodeVariablesDto> PluginVariablesMap);

internal sealed record NodeVariablesDto(
    Guid PluginId,
    IReadOnlyList<DynamicParameterDefinition> VariablesList);

internal sealed record DynamicParameterDefinition(
    string Id,
    string Name,
    bool Required,
    string DataType,
    [property: JsonPropertyName("list")] bool IsList,
    object? DefaultValue);
