using DataFlowBuilder.Mock.Fixtures;
using DataFlowBuilder.Mock.Contracts;

namespace DataFlowBuilder.Mock;

public sealed class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        var app = builder.Build();

        app.MapGet(
            "/api/v2/pipelines/{pipelineId:guid}/topology",
            GetTopology);
	app.MapPost(
    	    "/api/v1/state/{pipelineId:guid}/config",
    	    GetNodeConfigurations);
        app.Run();
    }

    private static IResult GetTopology(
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
    private static IResult GetNodeConfigurations(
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
}
