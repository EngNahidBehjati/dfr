namespace Dfr.MockData;

internal static class ScenarioIds
{
    private const int ExecutorScenarioCount = 52;

    internal static readonly Guid ComplexPipelineId =
        ComplexId(1);

    internal static readonly Guid ComplexPipelineNodeAId =
        ComplexId(12);

    internal static readonly Guid ComplexPipelineNodeBId =
        ComplexId(14);

    internal static Guid ComplexId(int number)
    {
        return Guid.Parse(
            FormattableString.Invariant(
                $"a1000000-0000-4000-8000-{number:D12}"));
    }

    internal static Guid ExecutorScenarioId(int number)
    {
        if (number < 1 || number > ExecutorScenarioCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(number),
                number,
                "Unknown built-in executor scenario number.");
        }

        return Guid.Parse(
            FormattableString.Invariant(
                $"a6000000-0000-4000-8000-{number:D12}"));
    }

    internal static IEnumerable<Guid> GetExecutorScenarioIds()
    {
        return Enumerable
            .Range(1, ExecutorScenarioCount)
            .Select(ExecutorScenarioId);
    }
}
