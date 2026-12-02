using DataFlowBuilder.Mock.Contracts;
using DataFlowBuilder.Mock.Fixtures;

namespace DataFlowBuilder.Mock.Endpoints;

internal static class BuilderEndpoints
{
    internal static IResult GetTopology(
        Guid pipelineId,
        long? version)
    {
        var pipeline = PipelineCatalog.Find(pipelineId);

        if (pipeline is null)
        {
            return Results.NotFound(new
            {
                message = $"Pipeline {pipelineId} was not found."
            });
        }

        var topology = pipeline.GetTopology(version);

        if (topology is null)
        {
            return Results.NotFound(new
            {
                message = $"Topology version {version} was not found."
            });
        }

        return Results.Ok(topology);
    }

    internal static IResult GetNodeConfigurations(
        Guid pipelineId,
        NodeConfigsRequest request)
    {
        var pipeline = PipelineCatalog.Find(pipelineId);

        if (pipeline is null)
        {
            return Results.NotFound(new
            {
                message = $"Pipeline {pipelineId} was not found."
            });
        }

        if (request.ConfigVersionList is null)
        {
            return Results.BadRequest(new
            {
                message = "configVersionList is required."
            });
        }

        var requestedNodeIds = new HashSet<Guid>();

        var configurations = new List<NodeConfigResponse>();

        foreach (var requestedConfig in request.ConfigVersionList)
        {
            if (requestedConfig is null ||
                requestedConfig.PluginId == Guid.Empty)
            {
                return Results.BadRequest(new
                {
                    message = "A valid pluginId is required."
                });
            }

            if (!requestedNodeIds.Add(requestedConfig.PluginId))
            {
                return Results.BadRequest(new
                {
                    message = "Duplicate pluginId."
                });
            }

            var configuration = pipeline.GetConfiguration(
            requestedConfig.PluginId,
            requestedConfig.Version);

            if (configuration is null)
            {
                return Results.NotFound(new
                {
                    message = pipeline.HasNodeConfiguration(
                        requestedConfig.PluginId)
                            ? "Node configuration version not found."
                            : "Node not found."
                });
            }

            configurations.Add(configuration);

        }

        return Results.Ok(
            new NodeConfigsResponse(configurations));
    }

    internal static IResult GetDynamicParameters(
        Guid pipelineId,
        DynamicParametersRequest request)
    {
        var pipeline = PipelineCatalog.Find(pipelineId);

        if (pipeline is null)
        {
            return Results.NotFound(new
            {
                message = $"Pipeline {pipelineId} was not found."
            });
        }

        if (request.PluginIdList is null)
        {
            return Results.BadRequest(new
            {
                message = "pluginIdList is required."
            });
        }

        var requestedNodeIds = new HashSet<Guid>();

        var nodeVariables = new List<NodeVariablesDto>();

        foreach (var nodeId in request.PluginIdList)
        {
            if (nodeId == Guid.Empty)
            {
                return Results.BadRequest(new
                {
                    message = "A valid pluginId is required."
                });
            }

            if (!requestedNodeIds.Add(nodeId))
            {
                return Results.BadRequest(new
                {
                    message = "Duplicate pluginId."
                });
            }

            var variables = pipeline.GetVariables(nodeId);

            if (variables is null)
            {
                return Results.NotFound(new
                {
                    message = "Node not found."
                });
            }

            if (variables.Count > 0)
            {
                nodeVariables.Add(
                    new NodeVariablesDto(nodeId, variables));
            }
        }

        return Results.Ok(
            new DynamicParametersResponse(nodeVariables));
    }
}
