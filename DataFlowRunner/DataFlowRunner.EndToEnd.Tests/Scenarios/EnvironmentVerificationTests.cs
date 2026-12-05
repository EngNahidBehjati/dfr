using System.Net;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using DataFlowRunner.EndToEnd.Tests.Clients;
using DataFlowRunner.EndToEnd.Tests.Contracts;
using DataFlowRunner.EndToEnd.Tests.Fixtures;
using DataFlowRunner.EndToEnd.Tests.Infrastructure;
using Xunit.Abstractions;

namespace DataFlowRunner.EndToEnd.Tests.Scenarios;



[Collection("E2E Environment")]
public sealed class EnvironmentVerificationTests
{
    private readonly ITestOutputHelper _output;

    public EnvironmentVerificationTests(
        ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task Environment_ShouldSupportControlledExecutionAndCleanup()
    {
        string repositoryRoot =
            Environment.GetEnvironmentVariable(
                "DFR_E2E_REPOSITORY_ROOT")

            ?? throw new InvalidOperationException(
                "DFR_E2E_REPOSITORY_ROOT is required.");

        var graph = new ComplexGraphFixture();

        var settings = new TestSettings(repositoryRoot);

        _output.WriteLine(
            $"Run ID: {settings.RunId}");

        _output.WriteLine(
            $"Artifacts: {settings.ArtifactDirectory}");

        _output.WriteLine(
            $"Kafka prefix: {settings.KafkaTopicPrefix}");

        string[] ownedConsumerGroups;

        await using (var environment =
            await TestEnvironment.LaunchAsync(
                settings,
                graph.ExecutionId))
        {
            environment.EnsureProcessesRunning();

            ownedConsumerGroups =
                environment.OwnedConsumerGroups.ToArray();

            Assert.Equal(3, ownedConsumerGroups.Length);

            using var scenarioTimeout =
                new CancellationTokenSource(
                    settings.ScenarioTimeout);

            CancellationToken token =
                scenarioTimeout.Token;

            using var runnerHttpClient =
                CreateHttpClient(
                    settings.RunnerBaseAddress,
                    settings.HttpTimeout);

            using var executorHttpClient =
                CreateHttpClient(
                    settings.ExecutorControlBaseAddress,
                    settings.HttpTimeout);

            var runner = new RunnerApiClient(
                runnerHttpClient);

            var executor = new ExecutorControlClient(
                executorHttpClient);

            var journal = new ExecutionJournalReader(
                settings.JournalPath);

            var initialEvents =
                await journal.ReadAsync(token);

            Assert.Empty(initialEvents);

            Guid nodeA = graph.NodeIds["A"];
            Guid nodeB = graph.NodeIds["B"];
            Guid nodeC = graph.NodeIds["C"];

            // Submit the execution request.

            using var response = await runner.RunAsync(
                graph.ExecutionId,
                graph.Version,
                graph.RunRequest,
                token);

            string responseBody =
                await response.Content.ReadAsStringAsync(
                    token);

            Assert.True(
                response.StatusCode == HttpStatusCode.OK,
                $"Run failed: {response.StatusCode}. " +
                responseBody);

            // Wait until both root reports are held.

            var rootEvents = await Eventually.UntilAsync(
                observe: ct => journal.ReadAsync(ct),

                condition: events =>
                    HasHeldReport(
                        events,
                        graph.ExecutionId,
                        nodeA) &&

                    HasHeldReport(
                        events,
                        graph.ExecutionId,
                        nodeB),

                description:
                    "Executor must hold reports for A and B.",

                timeout: settings.ObservationTimeout,

                pollingInterval: settings.PollingInterval,

                cancellationToken: token);

            Assert.Contains(
                rootEvents,
                item =>
                    item.GraphExecutionId ==
                        graph.ExecutionId &&
                    item.NodeId == nodeA &&
                    item.EventType == "CommandReceived" &&
                    item.MessageType == "ExecuteNodeCommand");

            Assert.Contains(
                rootEvents,
                item =>
                    item.GraphExecutionId ==
                        graph.ExecutionId &&
                    item.NodeId == nodeB &&
                    item.EventType == "CommandReceived" &&
                    item.MessageType == "ExecuteNodeCommand");

            // Release only A.

            await executor.CompleteNodeAsync(
                graph.ExecutionId,
                nodeA,
                token);

            // Verify Runner processed the report.

            var states = await Eventually.UntilAsync(
                observe: ct => runner.GetNodeStatesAsync(
                    graph.ExecutionId,
                    ct),

                condition: result =>
                    result.NodeExecutionStates.Any(node =>
                        node.NodeId == nodeA &&
                        node.ExecutionState == "Succeeded"),

                description:
                    "Node A must become Succeeded.",

                timeout: settings.ObservationTimeout,

                pollingInterval: settings.PollingInterval,

                cancellationToken: token);

            var nodeBState = Assert.Single(
                states.NodeExecutionStates.Where(
                    node => node.NodeId == nodeB));

            Assert.Equal(
                "Running",
                nodeBState.ExecutionState);

            // Verify Runner scheduled the dependent node.

            var finalEvents = await Eventually.UntilAsync(
                observe: ct => journal.ReadAsync(ct),

                condition: events =>
                    HasHeldReport(
                        events,
                        graph.ExecutionId,
                        nodeC),

                description:
                    "Executor must receive C after A succeeds.",

                timeout: settings.ObservationTimeout,

                pollingInterval: settings.PollingInterval,

                cancellationToken: token);

            Assert.Contains(
                finalEvents,
                item =>
                    item.GraphExecutionId ==
                        graph.ExecutionId &&
                    item.NodeId == nodeC &&
                    item.EventType == "CommandReceived" &&
                    item.MessageType == "ExecuteNodeCommand");

            Assert.Contains(
                finalEvents,
                item =>
                    item.GraphExecutionId ==
                        graph.ExecutionId &&
                    item.NodeId == nodeA &&
                    item.EventType == "ReportPublishReturned" &&
                    item.MessageType ==
                        "NodeExecutionSucceededReport");

            environment.EnsureProcessesRunning();
        }

        // Environment has now been disposed.

        await VerifyKafkaCleanupAsync(
            settings,
            ownedConsumerGroups);

        using (EnvironmentLease.Acquire(settings))
        {
            // Successful acquisition verifies that the lease
            // was released and required ports are available.
        }

        Assert.True(File.Exists(settings.JournalPath));

        foreach (string service in
            new[] { "runner", "builder", "executor" })
        {
            Assert.True(File.Exists(
                Path.Combine(
                    settings.ArtifactDirectory,
                    $"{service}.stdout.log")));

            Assert.True(File.Exists(
                Path.Combine(
                    settings.ArtifactDirectory,
                    $"{service}.stderr.log")));
        }

        _output.WriteLine(
            "Environment verification completed.");
    }

    private static bool HasHeldReport(
        IReadOnlyList<ExecutionEvent> events,
        Guid executionId,
        Guid nodeId)
    {
        return events.Any(item =>
            item.GraphExecutionId == executionId &&
            item.NodeId == nodeId &&
            item.EventType == "ReportHeld");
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

    private static async Task VerifyKafkaCleanupAsync(
        TestSettings settings,
        IReadOnlyCollection<string> ownedConsumerGroups)
    {
        using var admin = new AdminClientBuilder(
            new AdminClientConfig
            {
                BootstrapServers =
                    settings.KafkaBootstrapServer
            })
            .Build();

        await Eventually.UntilAsync(
            observe: async token =>
            {
                var metadata = admin.GetMetadata(
                    TimeSpan.FromSeconds(5));

                if (metadata.Brokers.Count == 0)
                {
                    throw new InvalidOperationException(
                        "Kafka broker is unavailable.");
                }

                string[] remainingTopics =
                    metadata.Topics
                        .Where(topic =>
                            topic.Topic.StartsWith(
                                settings.KafkaTopicPrefix,
                                StringComparison.Ordinal))
                        .Select(topic => topic.Topic)
                        .ToArray();

                var groups = await admin
                    .ListConsumerGroupsAsync(
                        new ListConsumerGroupsOptions
                        {
                            RequestTimeout =
                                TimeSpan.FromSeconds(5)
                        })
                    .WaitAsync(token);

                string[] remainingGroups =
                    groups.Valid
                        .Select(group => group.GroupId)
                        .Where(groupId =>
                            ownedConsumerGroups.Contains(
                                groupId))
                        .ToArray();

                return new
                {
                    RemainingTopics = remainingTopics,
                    RemainingGroups = remainingGroups
                };
            },

            condition: result =>
                result.RemainingTopics.Length == 0 &&
                result.RemainingGroups.Length == 0,

            description:
                "Owned Kafka resources must be removed.",

            timeout: TimeSpan.FromSeconds(30),

            pollingInterval: TimeSpan.FromSeconds(1));
    }
}
