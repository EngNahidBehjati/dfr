using Dfr.MockData;

namespace DataFlowBuilder.Mock.Scenarios;

internal static class ExecutorScenarioAliases
{
    private static readonly HashSet<Guid> Ids =
        ScenarioIds.GetExecutorScenarioIds()
            .ToHashSet();

    internal static Guid? BasePipelineId(Guid pipelineId)
    {
        return Ids.Contains(pipelineId)
            ? ScenarioIds.ComplexPipelineId
            : null;
    }
}
