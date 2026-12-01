using System.Text.Json;

namespace DataFlowBuilder.Mock.Contracts;

internal sealed record NodeConfigsRequest(
    IReadOnlyList<NodeConfigRequest?>? ConfigVersionList);

internal sealed record NodeConfigRequest(
    Guid PluginId,
    string? Version);

internal sealed record NodeConfigsResponse(
    IReadOnlyList<NodeConfigResponse> ExeConfigList);

internal sealed record NodeConfigResponse(
    Guid PluginId,
    string Version,
    JsonElement PluginExeJson);
