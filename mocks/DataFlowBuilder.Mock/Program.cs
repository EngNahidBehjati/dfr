using DataFlowBuilder.Mock.Endpoints;

namespace DataFlowBuilder.Mock;

public sealed class Program
{
    public static void Main(string[] args)
    {
        var app = BuildApplication(
            new WebApplicationOptions
            {
                Args = args
            });

        app.Run();
    }

    public static WebApplication BuildApplication(
        WebApplicationOptions options)
    {
        var builder = WebApplication.CreateBuilder(options);

        var app = builder.Build();

        app.MapGet(
            "/api/v2/pipelines/{pipelineId:guid}/topology",
            BuilderEndpoints.GetTopology);

        app.MapPost(
            "/api/v1/state/{pipelineId:guid}/config",
            BuilderEndpoints.GetNodeConfigurations);

        app.MapPost(
            "/api/v1/pipelines/{pipelineId:guid}/simple-variables",
            BuilderEndpoints.GetDynamicParameters);

        return app;
    }
}
