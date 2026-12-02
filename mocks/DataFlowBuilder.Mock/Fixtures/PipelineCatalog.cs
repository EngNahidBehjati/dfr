using System.Text.Json;
using DataFlowBuilder.Mock.Contracts;
using DataFlowBuilder.Mock.Scenarios;

namespace DataFlowBuilder.Mock.Fixtures;

internal static class PipelineCatalog
{
private static readonly IReadOnlyDictionary<
    Guid,
    PipelineFixture> Pipelines =
    new PipelineFixture[]
    {
        CreateSamplePipeline(),
        ComplexPipeline.Create(),
        ParameterPipeline.Create(),
        CreateSingleNodePipeline(),
        ChangePipeline.Create()
    }
    .ToDictionary(pipeline => pipeline.Id);
internal static void EnsureInitialized()
{
    if (Pipelines.Count == 0)
    {
        throw new InvalidOperationException(
            "Pipeline catalog must contain at least one fixture.");
    }
}

internal static PipelineFixture? Find(Guid pipelineId)
{
    if (Pipelines.TryGetValue(pipelineId, out var pipeline))
    {
        return pipeline;
    }

    var scenario = FaultScenarioCatalog.Find(pipelineId);

    var basePipelineId = scenario?.BasePipelineId
        ?? ExecutorScenarioAliases.BasePipelineId(pipelineId);

    return basePipelineId is Guid baseId
        ? Pipelines.GetValueOrDefault(baseId)
        : null;
}

    private static PipelineFixture CreateSamplePipeline()
{
    return new PipelineFixture(
        SamplePipeline.Id,
        [SamplePipeline.Response],
        SamplePipeline.NodeConfigs.Values,
        SamplePipeline.NodeVariables.ToDictionary(
            pair => pair.Key,
            pair => pair.Value.VariablesList));
}

    private static PipelineFixture CreateSingleNodePipeline()
    {
        var pipelineId = Guid.Parse(
            "a3000000-0000-4000-8000-000000000001");

        var nodeId = Guid.Parse(
            "a3000000-0000-4000-8000-000000000011");

        var topology = new TopologyDto(
            Plugins:
            [
                new NodeDto(nodeId, "Default", [], 1)
            ],

            Links: [],

            DataDestination: new ProcessorInfoDto(
                "PROCESSOR_LIST",
                Guid.Parse(
                    "a3000000-0000-4000-8000-000000000301")),

            ExecutionSettings: new ExecutionSettingsDto(
                "PIPELINE_EXECUTOR",
                null));

        return new PipelineFixture(
            pipelineId,
            [new TopologyResponse(1, topology)],
            [
                new NodeConfigResponse(
                    nodeId,
                    "1",
                    JsonSerializer.SerializeToElement(new { }))
            ],
            new Dictionary<
                Guid,
                IReadOnlyList<DynamicParameterDefinition>>());
    }
}
