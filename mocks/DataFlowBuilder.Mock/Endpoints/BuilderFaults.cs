using System.Globalization;
using DataFlowBuilder.Mock.Scenarios;

namespace DataFlowBuilder.Mock.Endpoints;

internal static class BuilderFaults
{
    internal static void Attach(
        RouteHandlerBuilder route,
        IConfiguration configuration,
        BuilderOperation operation)
    {
        var section = configuration.GetSection(
            "MockBuilder:Faults");

        var configuredMode = ReadMode(
            section[operation.ToString()]);

        var configuredUnversionedMode =
            operation == BuilderOperation.Topology
                ? ReadMode(section["TopologyWithoutVersion"])
                    ?? configuredMode
                : configuredMode;

        var targetPipelineId = ReadPipelineId(
            section["PipelineId"]);

        var delayMs = ReadDelay(
            section["DelayMs"]);

        route.AddEndpointFilter(async (context, next) =>
        {
            var request = context.HttpContext.Request;

            if (!Guid.TryParse(
                    request.RouteValues["pipelineId"]?.ToString(),
                    out var pipelineId))
            {
                return await next(context)
                    .ConfigureAwait(false);
            }

            var hasVersion = request.Query.ContainsKey("version");

            var mode = ResolveScenarioMode(
                pipelineId,
                operation,
                hasVersion);

            if (targetPipelineId is null ||
                targetPipelineId.Value == pipelineId)
            {
                var configuredOverride =
                    operation == BuilderOperation.Topology &&
                    !hasVersion
                        ? configuredUnversionedMode
                        : configuredMode;

                mode = configuredOverride ?? mode;
            }

            if (mode == FaultMode.None)
            {
                return await next(context)
                    .ConfigureAwait(false);
            }

            if (mode == FaultMode.Delay)
            {
                await Task.Delay(
                        delayMs,
                        context.HttpContext.RequestAborted)
                    .ConfigureAwait(false);

                return await next(context)
                    .ConfigureAwait(false);
            }

            if (mode == FaultMode.ConnectionAbort)
            {
                context.HttpContext.Abort();

                return Results.Empty;
            }

            return CreateFaultResponse(mode);
        });
    }

    private static FaultMode ResolveScenarioMode(
        Guid pipelineId,
        BuilderOperation operation,
        bool hasVersion)
    {
        var scenario = FaultScenarioCatalog.Find(pipelineId);

        if (scenario is null ||
            scenario.Operation != operation)
        {
            return FaultMode.None;
        }

        if (scenario.HasVersion.HasValue &&
            scenario.HasVersion.Value != hasVersion)
        {
            return FaultMode.None;
        }

        return scenario.Mode;
    }

    private static FaultMode? ReadMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Enum.TryParse<FaultMode>(
                value,
                ignoreCase: true,
                out var mode) ||
            !Enum.IsDefined(mode))
        {
            throw new InvalidOperationException(
                $"Unknown Builder fault mode: {value}.");
        }

        return mode;
    }

    private static Guid? ReadPipelineId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!Guid.TryParse(value, out var pipelineId) ||
            pipelineId == Guid.Empty)
        {
            throw new InvalidOperationException(
                "MockBuilder:Faults:PipelineId must be a valid GUID.");
        }

        return pipelineId;
    }

    private static int ReadDelay(string? value)
    {
        if (!int.TryParse(
                value ?? "30000",
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var delayMs) ||
            delayMs is < 1 or > 300000)
        {
            throw new InvalidOperationException(
                "MockBuilder:Faults:DelayMs must be between 1 and 300000.");
        }

        return delayMs;
    }

    private static IResult CreateFaultResponse(FaultMode mode)
    {
        return mode switch
        {
            FaultMode.BadRequest =>
                CreateError(400, "Simulated bad request."),

            FaultMode.Unauthorized =>
                CreateError(401, "Simulated unauthorized request."),

            FaultMode.Forbidden =>
                CreateError(403, "Simulated forbidden request."),

            FaultMode.NotFound =>
                CreateError(404, "Simulated resource not found."),

            FaultMode.InternalServerError =>
                CreateError(500, "Simulated Builder failure."),

            FaultMode.ServiceUnavailable =>
                CreateError(503, "Simulated Builder unavailability."),

            FaultMode.InvalidJson =>
                Results.Text(
                    "{ invalid json",
                    "application/json"),

            FaultMode.MissingFields =>
                Results.Text(
                    "{}",
                    "application/json"),

            FaultMode.EmptyBody =>
                Results.StatusCode(StatusCodes.Status200OK),

            FaultMode.NullBody =>
                Results.Text(
                    "null",
                    "application/json"),

            FaultMode.InvalidContentType =>
                Results.Text(
                    "<html>Unexpected response</html>",
                    "text/html"),

            _ => throw new InvalidOperationException(
                $"Unsupported fault response mode: {mode}.")
        };
    }

    private static IResult CreateError(
        int statusCode,
        string message)
    {
        return Results.Json(
            new
            {
                message,
                stackTrace =
                    "Simulated DataFlowBuilder stack trace."
            },
            statusCode: statusCode);
    }
}
