using System.Net;
using System.Text.Json;
using DataFlowRunner.EndToEnd.Tests.Clients;
using DataFlowRunner.EndToEnd.Tests.Contracts;
using DataFlowRunner.EndToEnd.Tests.Fixtures;
using DataFlowRunner.EndToEnd.Tests.Infrastructure;
using Xunit.Abstractions;

namespace DataFlowRunner.EndToEnd.Tests.Scenarios;

[Collection("E2E Environment")]
public sealed class RunComplexGraphTests
{
    private readonly ITestOutputHelper _output;

    public RunComplexGraphTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Run_ShouldExecuteComplexGraph_InDependencyOrder()
    {
        string repositoryRoot =
            Environment.GetEnvironmentVariable(
                "DFR_E2E_REPOSITORY_ROOT")
            ?? throw new InvalidOperationException(
                "DFR_E2E_REPOSITORY_ROOT is required.");

        var graph = new ComplexGraphFixture();

        var settings = new TestSettings(repositoryRoot);

        _output.WriteLine($"Run ID: {settings.RunId}");
        _output.WriteLine(
            $"Artifacts: {settings.ArtifactDirectory}");

        await using var environment =
            await TestEnvironment.LaunchAsync(
                settings,
                graph.ExecutionId);

        using var scenarioTimeout =
            new CancellationTokenSource(
                settings.ScenarioTimeout);

        CancellationToken token = scenarioTimeout.Token;

        using var runnerHttpClient = CreateHttpClient(
            settings.RunnerBaseAddress,
            settings.HttpTimeout);

        using var executorHttpClient = CreateHttpClient(
            settings.ExecutorControlBaseAddress,
            settings.HttpTimeout);

        var runner = new RunnerApiClient(
            runnerHttpClient);

        var executor = new ExecutorControlClient(
            executorHttpClient);

        var journal = new ExecutionJournalReader(
            settings.JournalPath);

        Assert.Empty(await journal.ReadAsync(token));

        using var response = await runner.RunAsync(
            graph.ExecutionId,
            graph.Version,
            graph.RunRequest,
            token);

        string responseBody =
            await response.Content.ReadAsStringAsync(token);

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Run API failed: {response.StatusCode}. " +
            responseBody);

        // Checkpoint 1
        await CheckpointAsync(
            "Initial execution",
            succeeded: "",
            running: "AB");

        // Checkpoint 2
        await CompleteAsync("A");

        await CheckpointAsync(
            "A completed",
            succeeded: "A",
            running: "BC");

        // Checkpoint 3
        await CompleteAsync("C");

        await CheckpointAsync(
            "C completed",
            succeeded: "AC",
            running: "BEF");

        // Checkpoint 4
        await CompleteAsync("E");

        await CheckpointAsync(
            "E completed; G must remain pending",
            succeeded: "ACE",
            running: "BF");

        // Checkpoint 5
        await CompleteAsync("F");

        await CheckpointAsync(
            "E and F completed; G can execute",
            succeeded: "ACEF",
            running: "BG");

        // Checkpoint 6
        await CompleteAsync("G");

        await CheckpointAsync(
            "G completed; H must remain pending",
            succeeded: "ACEFG",
            running: "B");

        // Checkpoint 7
        await CompleteAsync("B");

        await CheckpointAsync(
            "B completed",
            succeeded: "ABCEFG",
            running: "D");

        // Checkpoint 8
        await CompleteAsync("D");

        await CheckpointAsync(
            "D and G completed; H can execute",
            succeeded: "ABCDEFG",
            running: "H");

        // Checkpoint 9
        await CompleteAsync("H");

        await CheckpointAsync(
            "H completed; I and J can execute",
            succeeded: "ABCDEFGH",
            running: "IJ");

        // Checkpoint 10
        await CompleteAsync("I");

        await CheckpointAsync(
            "I completed",
            succeeded: "ABCDEFGHI",
            running: "J");

        // Checkpoint 11
        await CompleteAsync("J");

        await CheckpointAsync(
            "All nodes completed",
            succeeded: "ABCDEFGHIJ",
            running: "");

        var finalState =
            await runner.GetExecutionStateAsync(
                graph.ExecutionId,
                token);

        Assert.False(
            finalState.ExecutionStatus.Failed,
            finalState.ExecutionStatus.Message);

        Assert.Equal(
            graph.NodeIds.Count,
            finalState.NodeExecutionStates.Count);

        Assert.True(
            finalState.NodeExecutionStates
                .Select(node => node.NodeId)
                .ToHashSet()
                .SetEquals(graph.NodeIds.Values));

        Assert.All(
            finalState.NodeExecutionStates,
            node => Assert.Equal(
                "Succeeded",
                node.ExecutionState));

        var finalEvents =
            await journal.ReadAsync(token);

        VerifyExecutionHistory(
            graph,
            finalEvents);

        environment.EnsureProcessesRunning();

        _output.WriteLine(
            "Complex graph execution completed successfully.");

        async Task CompleteAsync(string nodeName)
        {
            environment.EnsureProcessesRunning();

            await executor.CompleteNodeAsync(
                graph.ExecutionId,
                graph.NodeIds[nodeName],
                token);
        }

        async Task CheckpointAsync(
            string description,
            string succeeded,
            string running)
        {
            environment.EnsureProcessesRunning();

            var expectedSucceeded =
                ResolveNodeIds(graph, succeeded);

            var expectedRunning =
                ResolveNodeIds(graph, running);

            var expectedExecuted =
                expectedSucceeded
                    .Concat(expectedRunning)
                    .ToHashSet();

            var expectedStates =
                graph.NodeIds.Values.ToDictionary(
                    nodeId => nodeId,
                    nodeId =>
                        expectedSucceeded.Contains(nodeId)
                            ? "Succeeded"
                            : expectedRunning.Contains(nodeId)
                                ? "Running"
                                : "Pending");

            await Eventually.UntilAsync(
                observe: ct =>
                    runner.GetNodeStatesAsync(
                        graph.ExecutionId,
                        ct),

                condition: result =>
                    MatchesExpectedStates(
                        result,
                        expectedStates),

                description:
                    $"{description}. Expected states: " +
                    JsonSerializer.Serialize(expectedStates),

                timeout: settings.ObservationTimeout,

                pollingInterval: settings.PollingInterval,

                cancellationToken: token);

            var events = await Eventually.UntilAsync(
                observe: ct => journal.ReadAsync(ct),

                condition: snapshot =>
                    expectedExecuted.All(nodeId =>
                        snapshot.Any(item =>
                            item.GraphExecutionId ==
                                graph.ExecutionId &&
                            item.NodeId == nodeId &&
                            item.EventType == "ReportHeld"))

                    && expectedSucceeded.All(nodeId =>
                        snapshot.Any(item =>
                            item.GraphExecutionId ==
                                graph.ExecutionId &&
                            item.NodeId == nodeId &&
                            item.EventType ==
                                "ReportPublishReturned" &&
                            item.MessageType ==
                                "NodeExecutionSucceededReport")),

                description:
                    $"{description}. Expected journal events.",

                timeout: settings.ObservationTimeout,

                pollingInterval: settings.PollingInterval,

                cancellationToken: token);

            Assert.All(
                events,
                item => Assert.Equal(
                    graph.ExecutionId,
                    item.GraphExecutionId));

            AssertEventNodes(
                events.Where(item =>
                    item.EventType == "CommandReceived" &&
                    item.MessageType == "ExecuteNodeCommand"),
                expectedExecuted);

            AssertEventNodes(
                events.Where(item =>
                    item.EventType == "ReportHeld"),
                expectedExecuted);

            AssertEventNodes(
                events.Where(item =>
                    item.EventType == "ReportReleased"),
                expectedSucceeded);

            AssertEventNodes(
                events.Where(item =>
                    item.EventType ==
                        "ReportPublishRequested" &&
                    item.MessageType ==
                        "NodeExecutionSucceededReport"),
                expectedSucceeded);

            AssertEventNodes(
                events.Where(item =>
                    item.EventType ==
                        "ReportPublishReturned" &&
                    item.MessageType ==
                        "NodeExecutionSucceededReport"),
                expectedSucceeded);

            environment.EnsureProcessesRunning();

            _output.WriteLine(
                $"PASS: {description}");
        }
    }

    private static HashSet<Guid> ResolveNodeIds(
        ComplexGraphFixture graph,
        string nodeNames)
    {
        return nodeNames
            .Select(name =>
                graph.NodeIds[name.ToString()])
            .ToHashSet();
    }

    private static bool MatchesExpectedStates(
        NodeStatesResponse response,
        IReadOnlyDictionary<Guid, string> expected)
    {
        var actual = response.NodeExecutionStates
            .ToDictionary(
                node => node.NodeId,
                node => node.ExecutionState);

        return actual.Count == expected.Count &&
               expected.All(item =>
                   actual.TryGetValue(
                       item.Key,
                       out string? state) &&
                   state == item.Value);
    }

    private static void AssertEventNodes(
        IEnumerable<ExecutionEvent> events,
        IReadOnlySet<Guid> expected)
    {
        Guid[] actual = events
            .Select(item =>
                item.NodeId ??
                throw new InvalidDataException(
                    "Expected a node-specific event."))
            .ToArray();

        Assert.Equal(
            expected.Count,
            actual.Length);

        Assert.True(
            actual.ToHashSet().SetEquals(expected),
            $"Expected nodes: {string.Join(", ", expected)}. " +
            $"Actual nodes: {string.Join(", ", actual)}");
    }

    private static void VerifyExecutionHistory(
        ComplexGraphFixture graph,
        IReadOnlyList<ExecutionEvent> events)
    {
        Assert.All(
            events,
            item => Assert.Equal(
                graph.ExecutionId,
                item.GraphExecutionId));

        var commands = events
            .Where(item =>
                item.EventType == "CommandReceived" &&
                item.MessageType == "ExecuteNodeCommand")
            .ToArray();

        var reports = events
            .Where(item =>
                item.EventType == "ReportPublishRequested" &&
                item.MessageType ==
                    "NodeExecutionSucceededReport")
            .ToArray();

        AssertEventNodes(
            commands,
            graph.NodeIds.Values.ToHashSet());

        AssertEventNodes(
            reports,
            graph.NodeIds.Values.ToHashSet());

        VerifyInitialization(graph, events);

        VerifyCommandPayloads(graph, commands);

        VerifyDependencyOrder(
            graph,
            commands,
            reports,
            events);

        Assert.DoesNotContain(
            events,
            item => item.MessageType is
                "NodeExecutionFailedReport" or
                "NodeExecutionCanceledReport" or
                "GraphInitializationNotRequestedReport");

        Assert.DoesNotContain(
            events,
            item =>
                item.EventType == "CommandReceived" &&
                item.MessageType is not
                    "ExecuteNodeCommand" and not
                    "InitializeDataFlowExecutionCommand");
    }

    private static void VerifyInitialization(
        ComplexGraphFixture graph,
        IReadOnlyList<ExecutionEvent> events)
    {
        var initialization = Assert.Single(
            events.Where(item =>
                item.EventType == "CommandReceived" &&
                item.MessageType ==
                    "InitializeDataFlowExecutionCommand"));

        Assert.Equal(
            graph.ExecutionId,
            initialization.Payload
                .GetProperty("graphExecutionId")
                .GetGuid());

        Assert.Equal(
            graph.ExecutionId,
            initialization.Payload
                .GetProperty("dataFlowId")
                .GetGuid());

        Assert.Equal(
            graph.ExpectedUserId,
            initialization.Payload
                .GetProperty("userId")
                .GetGuid());

        Assert.Equal(
            graph.ProcessorId,
            initialization.Payload
                .GetProperty("processorInfo")
                .GetProperty("processorId")
                .GetGuid());

        var initializationReport = Assert.Single(
            events.Where(item =>
                item.EventType ==
                    "ReportPublishReturned" &&
                item.MessageType ==
                    "DataFlowExecutionInitializedReport"));

        Assert.True(
            initializationReport.Payload
                .GetProperty("isSucceeded")
                .GetBoolean());

        Assert.All(
            events.Where(item =>
                item.EventType == "CommandReceived" &&
                item.MessageType == "ExecuteNodeCommand"),
            command => Assert.True(
                initialization.Sequence < command.Sequence));
    }

    private static void VerifyCommandPayloads(
        ComplexGraphFixture graph,
        IReadOnlyCollection<ExecutionEvent> commands)
    {
        foreach (var node in graph.NodeIds)
        {
            var command = Assert.Single(
                commands.Where(item =>
                    item.NodeId == node.Value));

            JsonElement payload = command.Payload;

            Assert.Equal(
                graph.ExecutionId,
                payload.GetProperty("graphExecutionId")
                    .GetGuid());

            Assert.Equal(
                graph.ExpectedUserId,
                payload.GetProperty("userId")
                    .GetGuid());

            Assert.Equal(
                node.Value,
                payload.GetProperty("nodeId")
                    .GetGuid());

            string configJson =
                payload.GetProperty("config").GetString()
                ?? throw new InvalidDataException(
                    $"Missing config for node {node.Key}.");

            using var config =
                JsonDocument.Parse(configJson);

            Assert.Equal(
                graph.ExpectedOperations[node.Key],
                config.RootElement
                    .GetProperty("operation")
                    .GetString());

            Assert.Equal(
                0,
                payload.GetProperty("dynamicParameters")
                    .GetArrayLength());

            Assert.Equal(
                JsonValueKind.Null,
                payload.GetProperty("portConnections")
                    .ValueKind);
        }
    }

    private static void VerifyDependencyOrder(
        ComplexGraphFixture graph,
        IReadOnlyCollection<ExecutionEvent> commands,
        IReadOnlyCollection<ExecutionEvent> reports,
        IReadOnlyCollection<ExecutionEvent> events)
    {
        (string Parent, string Child)[] dependencies =
        [
            ("A", "C"),
            ("B", "D"),
            ("C", "E"),
            ("C", "F"),
            ("E", "G"),
            ("F", "G"),
            ("G", "H"),
            ("D", "H"),
            ("H", "I"),
            ("H", "J")
        ];

        var commandByNode =
            commands.ToDictionary(
                item => item.NodeId!.Value);

        var reportByNode =
            reports.ToDictionary(
                item => item.NodeId!.Value);

        foreach (var dependency in dependencies)
        {
            Guid parent =
                graph.NodeIds[dependency.Parent];

            Guid child =
                graph.NodeIds[dependency.Child];

            Assert.True(
                reportByNode[parent].Sequence <
                    commandByNode[child].Sequence,

                $"Node {dependency.Child} executed " +
                $"before the success report of " +
                $"{dependency.Parent} was requested.");
        }

        long lastRootCommand = Math.Max(
            commandByNode[graph.NodeIds["A"]].Sequence,
            commandByNode[graph.NodeIds["B"]].Sequence);

        long firstRootRelease = events
            .Where(item =>
                item.EventType == "ReportReleased" &&
                (item.NodeId == graph.NodeIds["A"] ||
                 item.NodeId == graph.NodeIds["B"]))
            .Min(item => item.Sequence);

        Assert.True(
            lastRootCommand < firstRootRelease,
            "Both roots must execute before either is released.");

        foreach (Guid nodeId in graph.NodeIds.Values)
        {
            Assert.True(
                commandByNode[nodeId].Sequence <
                reportByNode[nodeId].Sequence);
        }
    }

    private static HttpClient CreateHttpClient(
        Uri baseAddress,
        TimeSpan timeout)
    {
        return new HttpClient(
            new HttpClientHandler
            {
                AllowAutoRedirect = false,
                UseProxy = false
            })
        {
            BaseAddress = baseAddress,
            Timeout = timeout
        };
    }
}
