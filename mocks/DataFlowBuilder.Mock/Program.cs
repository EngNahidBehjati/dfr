using DataFlowBuilder.Mock.Endpoints;
using DataFlowBuilder.Mock.Scenarios;
using DataFlowBuilder.Mock.Fixtures;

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
        PipelineCatalog.EnsureInitialized();
        var builder = WebApplication.CreateBuilder(options);

        var app = builder.Build();

        BuilderFaults.Attach(
            app.MapGet(
                "/api/v2/pipelines/{pipelineId:guid}/topology",
                BuilderEndpoints.GetTopology),
            app.Configuration,
            BuilderOperation.Topology);

        BuilderFaults.Attach(
            app.MapPost(
                "/api/v1/state/{pipelineId:guid}/config",
                BuilderEndpoints.GetNodeConfigurations),
            app.Configuration,
            BuilderOperation.Configuration);

        BuilderFaults.Attach(
            app.MapPost(
                "/api/v1/pipelines/{pipelineId:guid}/simple-variables",
                BuilderEndpoints.GetDynamicParameters),
            app.Configuration,
            BuilderOperation.DynamicParameters);

        return app;
    }
}
