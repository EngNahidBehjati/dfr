using DataFlowBuilder.Mock.Fixtures;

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
}
