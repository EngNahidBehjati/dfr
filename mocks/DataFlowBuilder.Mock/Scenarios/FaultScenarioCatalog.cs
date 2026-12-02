namespace DataFlowBuilder.Mock.Scenarios;

using DataFlowBuilder.Mock.Fixtures;

internal enum FaultMode
{
    None,
    BadRequest,
    Unauthorized,
    Forbidden,
    NotFound,
    InternalServerError,
    ServiceUnavailable,
    Delay,
    InvalidJson,
    MissingFields,
    EmptyBody,
    NullBody,
    InvalidContentType,
    ConnectionAbort
}

internal enum BuilderOperation
{
    Topology,
    Configuration,
    DynamicParameters
}

internal sealed record FaultScenario(
    Guid BasePipelineId,
    BuilderOperation Operation,
    FaultMode Mode,
    bool? HasVersion = null);

internal static class FaultScenarioCatalog
{
    private static readonly IReadOnlyDictionary<Guid, FaultScenario>
        Scenarios = new Dictionary<Guid, FaultScenario>
        {
            [Id(1)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.Unauthorized,
                HasVersion: false),

            [Id(2)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.NotFound,
                HasVersion: false),

            [Id(3)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.ServiceUnavailable,
                HasVersion: false),

            [Id(4)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.InternalServerError,
                HasVersion: true),

            [Id(5)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Configuration,
                FaultMode.InternalServerError),

            [Id(6)] = new(
                ParameterPipeline.PipelineId,
                BuilderOperation.DynamicParameters,
                FaultMode.ServiceUnavailable),

            [Id(7)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Configuration,
                FaultMode.Delay),

            [Id(8)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.InvalidJson,
                HasVersion: true),

            [Id(9)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.MissingFields,
                HasVersion: true),

            [Id(10)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.EmptyBody,
                HasVersion: true),

            [Id(11)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.NullBody,
                HasVersion: true),

            [Id(12)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.InvalidContentType,
                HasVersion: true),

            [Id(13)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Configuration,
                FaultMode.ConnectionAbort),

            [Id(14)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Configuration,
                FaultMode.BadRequest),

            [Id(15)] = new(
                ComplexPipeline.PipelineId,
                BuilderOperation.Topology,
                FaultMode.Forbidden,
                HasVersion: false)
        };

    internal static FaultScenario? Find(Guid pipelineId)
    {
        return Scenarios.GetValueOrDefault(pipelineId);
    }

    private static Guid Id(int number)
    {
        return Guid.Parse(
            FormattableString.Invariant(
                $"a5000000-0000-4000-8000-{number:D12}"));
    }
}
