using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using NodeExecutorEngine.Mock.Handlers;
using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Simulation;
using Wolverine;

namespace NodeExecutorEngine.Mock.Endpoints;

internal static class TestControlEndpoints
{
    internal static void Map(
        IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(
    "/test/health",
    () => Results.NoContent());
	endpoints.MapPost(
            "/test/executions/{executionId:guid}" +
            "/nodes/{nodeId:guid}/complete",
            CompleteNodeAsync);
    }

    private static async Task<IResult> CompleteNodeAsync(
        Guid executionId,
        Guid nodeId,
        [FromServices] ExecutorSimulator simulator,
        [FromServices] IMessageBus bus,
        [FromServices] ExecutionJournal journal)
    {
        if (executionId == Guid.Empty ||
            nodeId == Guid.Empty)
        {
            return Results.BadRequest(new
            {
                message =
                    "Execution ID and node ID must not be empty."
            });
        }

        bool released = await ReportDelivery.ReleaseHeldAsync(
                executionId,
                nodeId,
                simulator,
                bus,
                journal)
            .ConfigureAwait(false);

        if (!released)
        {
            return Results.Conflict(new
            {
                message =
                    "No releasable report exists for the specified node.",

                executionId,

                nodeId
            });
        }

        return Results.NoContent();
    }
}
