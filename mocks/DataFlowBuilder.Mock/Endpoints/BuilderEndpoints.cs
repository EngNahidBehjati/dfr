using DataFlowBuilder.Mock.Contracts;
using DataFlowBuilder.Mock.Fixtures;

namespace DataFlowBuilder.Mock.Endpoints;

internal static class BuilderEndpoints
{
    internal static IResult GetTopology(
        Guid pipelineId,
        long? version)
    {
        if (pipelineId != SamplePipeline.Id)
        {
            return Results.NotFound();
        }

        if (version.HasValue &&
            version.Value != SamplePipeline.Version)
        {
            return Results.NotFound();
        }

        return Results.Ok(SamplePipeline.Response);
    }

    internal static IResult GetNodeConfigurations(
        Guid pipelineId,
        NodeConfigsRequest request)
    {
        if (pipelineId != SamplePipeline.Id)
        {
            return Results.NotFound(new
            {
                message = "Pipeline not found."
            });
        }

        var requestedConfigs = request.ConfigVersionList;

        if (requestedConfigs is null)
        {
            return Results.BadRequest(new
            {
                message = "configVersionList is required."
            });
        }

        var configurations =
            new List<NodeConfigResponse>(requestedConfigs.Count);

        var requestedNodeIds = new HashSet<Guid>();

        foreach (var requestedNode in requestedConfigs)
        {
            if (requestedNode is null ||
                requestedNode.PluginId == Guid.Empty)
            {
                return Results.BadRequest(new
                {
                    message = "A valid pluginId is required."
                });
            }

            if (!requestedNodeIds.Add(requestedNode.PluginId))
            {
                return Results.BadRequest(new
                {
                    message = "Duplicate pluginId."
                });
            }

            if (!SamplePipeline.NodeConfigs.TryGetValue(
                    requestedNode.PluginId,
                    out var configuration))
            {
                return Results.NotFound(new
                {
                    message = "Node not found."
                });
            }

            if (requestedNode.Version is not null &&
                requestedNode.Version != configuration.Version)
            {
                return Results.NotFound(new
                {
                    message = "Node configuration version not found."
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
        if (pipelineId != SamplePipeline.Id)
        {
            return Results.NotFound(new
            {
                message = "Pipeline not found."
            });
        }

        var requestedNodes = request.PluginIdList;

        if (requestedNodes is null)
        {
            return Results.BadRequest(new
            {
                message = "pluginIdList is required."
            });
        }

        var requestedNodeIds = new HashSet<Guid>();

        var variables =
            new List<NodeVariablesDto>(requestedNodes.Count);

        foreach (var nodeId in requestedNodes)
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

            if (!SamplePipeline.NodeVariables.TryGetValue(
                    nodeId,
                    out var nodeVariables))
            {
                return Results.NotFound(new
                {
                    message = "Node not found."
                });
            }

            if (nodeVariables.VariablesList.Count > 0)
            {
                variables.Add(nodeVariables);
            }
        }

        return Results.Ok(
            new DynamicParametersResponse(variables));
    }
}
