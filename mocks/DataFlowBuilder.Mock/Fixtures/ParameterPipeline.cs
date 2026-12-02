using System.Text.Json;
using DataFlowBuilder.Mock.Contracts;

namespace DataFlowBuilder.Mock.Fixtures;

internal static class ParameterPipeline
{
    internal static readonly Guid PipelineId = Id(1);

    internal static readonly Guid RootAId = Id(11);
    internal static readonly Guid RootBId = Id(12);
    internal static readonly Guid JoinId = Id(13);
    internal static readonly Guid IndependentNodeId = Id(14);

    internal static PipelineFixture Create()
    {
        var topology = new TopologyDto(
            Plugins:
            [
                new NodeDto(
                    RootAId,
                    "Default",
                    [new PortDto(Id(101), "Out")],
                    1),

                new NodeDto(
                    RootBId,
                    "Default",
                    [new PortDto(Id(102), "Out")],
                    1),

                new NodeDto(
                    JoinId,
                    "Default",
                    [
                        new PortDto(Id(103), "In"),
                        new PortDto(Id(104), "In")
                    ],
                    1),

                new NodeDto(
                    IndependentNodeId,
                    "Default",
                    [],
                    1)
            ],

            Links:
            [
                new EdgeDto(
                    Id(201),
                    Id(101),
                    Id(103),
                    RootAId,
                    JoinId),

                new EdgeDto(
                    Id(202),
                    Id(102),
                    Id(104),
                    RootBId,
                    JoinId)
            ],

            DataDestination: new ProcessorInfoDto(
                "PROCESSOR_LIST",
                Id(301)),

            ExecutionSettings: new ExecutionSettingsDto(
                "PIPELINE_EXECUTOR",
                null));

        var configurations = topology.Plugins
            .Select(node => new NodeConfigResponse(
                node.Id,
                "1",
                JsonSerializer.SerializeToElement(new { })))
            .ToArray();

        var sharedParameter = Parameter(
            401,
            "start_date",
            "DATE",
            required: true,
            isList: false,
            defaultValue: "2026-01-01");

        var variables = new Dictionary<
            Guid,
            IReadOnlyList<DynamicParameterDefinition>>
        {
            [RootAId] =
            [
                sharedParameter,

                Parameter(
                    402,
                    "minimum_age",
                    "INTEGER",
                    required: true,
                    isList: false,
                    defaultValue: null)
            ],

            [RootBId] =
            [
                sharedParameter
            ],

            [JoinId] =
            [
                Parameter(410, "integer_value",
                    "INTEGER", false, false, 25),

                Parameter(411, "integer_values",
                    "INTEGER", false, true, new[] { 10, 20 }),

                Parameter(412, "float_value",
                    "FLOAT", false, false, 12.5),

                Parameter(413, "float_values",
                    "FLOAT", false, true, new[] { 1.5, 2.5 }),

                Parameter(414, "boolean_value",
                    "BOOLEAN", false, false, true),

                Parameter(415, "boolean_values",
                    "BOOLEAN", false, true, new[] { true, false }),

                Parameter(416, "text_value",
                    "TEXT", false, false, "Germany"),

                Parameter(417, "text_values",
                    "TEXT", false, true,
                    new[] { "Germany", "France" }),

                Parameter(418, "date_value",
                    "DATE", false, false, "2026-01-01"),

                Parameter(419, "date_values",
                    "DATE", false, true,
                    new[] { "2026-01-01", "2026-02-01" }),

                Parameter(420, "time_value",
                    "TIME", false, false, "09:30:00"),

                Parameter(421, "time_values",
                    "TIME", false, true,
                    new[] { "09:30:00", "12:00:00" }),

                Parameter(422, "datetime_value",
                    "DATETIME", false, false,
                    "2026-01-01T09:30:00"),

                Parameter(423, "datetime_values",
                    "DATETIME", false, true,
                    new[]
                    {
                        "2026-01-01T09:30:00",
                        "2026-02-01T12:00:00"
                    }),

                Parameter(424, "uuid_value",
                    "UUID", false, false, Id(501).ToString()),

                Parameter(425, "uuid_values",
                    "UUID", false, true,
                    new[] { Id(501).ToString(), Id(502).ToString() }),

                Parameter(426, "empty_list",
                    "TEXT", false, true, Array.Empty<string>()),

                Parameter(427, "optional_value",
                    "TEXT", false, false, null)
            ]
        };

        return new PipelineFixture(
            PipelineId,
            [new TopologyResponse(1, topology)],
            configurations,
            variables);
    }

    private static DynamicParameterDefinition Parameter(
        int number,
        string name,
        string dataType,
        bool required,
        bool isList,
        object? defaultValue)
    {
        return new DynamicParameterDefinition(
            Id(number).ToString(),
            name,
            required,
            dataType,
            isList,
            defaultValue);
    }

    private static Guid Id(int number)
    {
        return Guid.Parse(
            FormattableString.Invariant(
                $"a2000000-0000-4000-8000-{number:D12}"));
    }
}
