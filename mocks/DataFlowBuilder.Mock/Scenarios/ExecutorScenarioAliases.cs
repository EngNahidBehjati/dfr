using DataFlowBuilder.Mock.Fixtures;

namespace DataFlowBuilder.Mock.Scenarios;

internal static class ExecutorScenarioAliases
{
    private static readonly HashSet<Guid> Ids =
        Enumerable.Range(1, 40)
            .Select(number => Guid.Parse(
                FormattableString.Invariant(
                    $"a6000000-0000-4000-8000-{number:D12}")))
            .ToHashSet();

    internal static Guid? BasePipelineId(Guid pipelineId)
    {
        return Ids.Contains(pipelineId)
            ? ComplexPipeline.PipelineId
            : null;
    }
}
