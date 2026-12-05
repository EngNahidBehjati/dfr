using System.Globalization;
using System.Text.Json;

namespace DataFlowRunner.EndToEnd.Tests.Fixtures;

internal sealed class ComplexGraphFixture
{
    public Guid ExecutionId { get; } = Id(1);

    public long Version { get; } = 1;

    public Guid ProcessorId { get; } = Id(301);

    public Guid ExpectedUserId { get; } = Guid.Parse(
        "e1185264-5717-4565-b3fc-2c963f36af12");

    public IReadOnlyDictionary<string, Guid> NodeIds { get; } =
        new Dictionary<string, Guid>
        {
            ["A"] = Id(11),
            ["B"] = Id(12),
            ["C"] = Id(13),
            ["D"] = Id(14),
            ["E"] = Id(15),
            ["F"] = Id(16),
            ["G"] = Id(17),
            ["H"] = Id(18),
            ["I"] = Id(19),
            ["J"] = Id(20)
        };

    public IReadOnlyDictionary<string, string>
        ExpectedOperations { get; } =
            new Dictionary<string, string>
            {
                ["A"] = "LoadOrders",
                ["B"] = "LoadCosts",
                ["C"] = "FilterOrders",
                ["D"] = "AggregateCosts",
                ["E"] = "CalculateRevenue",
                ["F"] = "CalculateDiscounts",
                ["G"] = "CalculateNetRevenue",
                ["H"] = "CalculateProfit",
                ["I"] = "GenerateReport",
                ["J"] = "ExportResults"
            };

    public JsonElement RunRequest { get; } =
        JsonSerializer.SerializeToElement(new
        {
            dynamicParameters = Array.Empty<object>()
        });

    private static Guid Id(int number)
    {
        return Guid.Parse(
            FormattableString.Invariant(
                $"e2e00000-0000-4000-8000-{number:D12}"));
    }
}
