using DataFlowBuilder.Mock.Fixtures;

namespace DataFlowBuilder.Mock.Scenarios;

// These are test IDs; the executor selects the fault. Builder only supplies normal data.
internal static class ExecutorScenarioAliases
{
    private static readonly HashSet<Guid> Ids = Enumerable.Range(1, 52)
        .Select(number => Guid.Parse(FormattableString.Invariant($"a6000000-0000-4000-8000-{number:D12}")))
        .ToHashSet();

    internal static Guid? BasePipelineId(Guid pipelineId) =>
        Ids.Contains(pipelineId) ? ComplexPipeline.PipelineId : null;
}
