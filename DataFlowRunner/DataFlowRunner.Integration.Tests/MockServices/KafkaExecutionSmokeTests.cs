using Confluent.Kafka;
using Confluent.Kafka.Admin;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using DataFlowRunner.Integration.Tests.Common;
using DataFlowRunner.Integration.Tests.Common.Constants;
using DataFlowRunner.NodeExecutionStates.DataTransferObjects;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DataFlowRunner.Integration.Tests.MockServices;

public sealed class KafkaSmokeFactAttribute : FactAttribute
{
    public KafkaSmokeFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(
                "DFR_KAFKA_SMOKE") != "1")
        {
            Skip = "Requires the local Kafka and mock services.";
        }
    }
}

public sealed class KafkaExecutionSmokeTests
{
    private static readonly Guid PipelineId = new(
        "a1000000-0000-4000-8000-000000000001");

    private static readonly Guid[] ExpectedNodeIds =
    [
        Guid.Parse(
            "a1000000-0000-4000-8000-000000000011"),

        Guid.Parse(
            "a1000000-0000-4000-8000-000000000012"),

        Guid.Parse(
            "a1000000-0000-4000-8000-000000000013"),

        Guid.Parse(
            "a1000000-0000-4000-8000-000000000014"),

        Guid.Parse(
            "a1000000-0000-4000-8000-000000000015")
    ];

    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web)
        {
            Converters =
            {
                new JsonStringEnumConverter()
            }
        };

    [KafkaSmokeFact]
    public async Task Run_ShouldCompleteComplexPipeline_OverRealKafka()
    {
        // Arrange

        using var factory =
            WebApplicationFactoryCreator.Create(
                dataFlowBuilderAddress:
                    "http://127.0.0.1:5000",

                useRealKafka: true);

        using var client = factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost")
            });

        client.Timeout = TimeSpan.FromSeconds(30);

        client.DefaultRequestHeaders.Add(
            "Cookie",
            AccessManagementTestConstants.AuthCookie);

        await WaitForKafkaConsumersAsync()
            .ConfigureAwait(true);

        // Act

        using var response = await client.PostAsJsonAsync(
                $"api/data-flow-executions/{PipelineId}/run" +
                "?dataFlowVersion=1",
                new
                {
                    dynamicParameters = Array.Empty<object>()
                })
            .ConfigureAwait(true);

        var responseBody = await response.Content
            .ReadAsStringAsync()
            .ConfigureAwait(true);

        // Assert: request accepted

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Run API failed: {response.StatusCode}. " +
            responseBody);

        // Assert: execution eventually completed

        await AssertAllNodesSucceededAsync(client)
            .ConfigureAwait(true);
    }
    private static bool HasAssignment(
    ConsumerGroupDescription group,
    string topic)
{
    return !group.Error.IsError &&
           group.State == ConsumerGroupState.Stable &&
           group.Members.Any(member =>
               member.Assignment is not null &&
               member.Assignment.TopicPartitions.Any(partition =>
                   partition.Topic == topic &&
                   partition.Partition.Value == 0));
}

    private static async Task AssertAllNodesSucceededAsync(
        HttpClient client)
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(60));

        DataFlowNodeExecutionStatesDto? lastState = null;

        try
        {
            while (!timeout.IsCancellationRequested)
            {
                lastState = await client
                    .GetFromJsonAsync<DataFlowNodeExecutionStatesDto>(
                        $"api/data-flow-executions/{PipelineId}/node-states",
                        JsonOptions,
                        timeout.Token)
                    .ConfigureAwait(true);

                if (lastState is not null &&
                    AllNodesSucceeded(lastState))
                {
                    return;
                }

                await Task.Delay(
                        TimeSpan.FromMilliseconds(250),
                        timeout.Token)
                    .ConfigureAwait(true);
            }
        }
        catch (OperationCanceledException)
            when (timeout.IsCancellationRequested)
        {
            // Report the last observed state below.
        }

        Assert.True(
            lastState is not null &&
            AllNodesSucceeded(lastState),

            "Pipeline did not reach the expected state. " +
            "Last observed state: " +
            JsonSerializer.Serialize(lastState, JsonOptions));
    }

    private static bool AllNodesSucceeded(
        DataFlowNodeExecutionStatesDto state)
    {
        var nodes = state.NodeExecutionStates;

        return nodes.Count == ExpectedNodeIds.Length &&
               nodes.Select(node => node.NodeId)
                   .ToHashSet()
                   .SetEquals(ExpectedNodeIds) &&
               nodes.All(node =>
                   node.NodeExecutionStateDto ==
                   NodeExecutionStateDto.Succeeded);
    }

private static async Task WaitForKafkaConsumersAsync()
{
    var bootstrapServer =
        Environment.GetEnvironmentVariable(
            "AppSettings__NodeExecutorEngine__DataFlowExecutionKafkaBootstrap")
        ??
        Environment.GetEnvironmentVariable(
            "AppSettings__Kafka__BootstrapServer")
        ??
        throw new InvalidOperationException(
            "Kafka bootstrap server is not configured.");

    var prefix =
        Environment.GetEnvironmentVariable(
            "AppSettings__Kafka__TopicPrefix");

    var executorGroup =
        Environment.GetEnvironmentVariable(
            "AppSettings__Kafka__ConsumerGroupId");

    if (string.IsNullOrWhiteSpace(prefix) ||
        string.IsNullOrWhiteSpace(executorGroup))
    {
        throw new InvalidOperationException(
            "Load local-kafka-env.sh before running this test.");
    }

    using var admin = new AdminClientBuilder(
        new AdminClientConfig
        {
            BootstrapServers = bootstrapServer
        })
        .Build();

    using var timeout = new CancellationTokenSource(
        TimeSpan.FromSeconds(45));

    var requestTimeout = TimeSpan.FromSeconds(5);

    var lastObservation = "No consumer groups observed.";

    try
    {
        while (!timeout.IsCancellationRequested)
        {
            try
            {
                var groups = await admin
                    .ListConsumerGroupsAsync(
                        new ListConsumerGroupsOptions
                        {
                            RequestTimeout = requestTimeout
                        })
                    .WaitAsync(timeout.Token)
                    .ConfigureAwait(true);

                var relevantGroups = groups.Valid
                    .Where(group =>
                        group.GroupId == executorGroup ||
                        group.GroupId.StartsWith(
                            "dataflow-report-consumer-",
                            StringComparison.Ordinal))
                    .Select(group => group.GroupId)
                    .Distinct()
                    .ToArray();

                if (relevantGroups.Length > 0)
                {
                    var descriptions = await admin
                        .DescribeConsumerGroupsAsync(
                            relevantGroups,
                            new DescribeConsumerGroupsOptions
                            {
                                RequestTimeout = requestTimeout
                            })
                        .WaitAsync(timeout.Token)
                        .ConfigureAwait(true);

                    var consumers =
                        descriptions.ConsumerGroupDescriptions;

                    var executorReady = consumers.Any(group =>
                        group.GroupId == executorGroup &&
                        HasAssignment(
                            group,
                            prefix + "dataflow-command"));

                    var runnerReady = consumers.Any(group =>
                        group.GroupId.StartsWith(
                            "dataflow-report-consumer-",
                            StringComparison.Ordinal) &&
                        HasAssignment(
                            group,
                            prefix + "dataflow-report"));

                    lastObservation =
                        $"Executor ready: {executorReady}; " +
                        $"Runner ready: {runnerReady}; " +
                        $"Groups: {string.Join(", ", relevantGroups)}";

                    if (executorReady && runnerReady)
                    {
                        return;
                    }
                }
                else
                {
                    lastObservation =
                        "No matching consumer groups found.";
                }
            }
            catch (KafkaException exception)
            {
                lastObservation = exception.Message;
            }

            await Task.Delay(
                    TimeSpan.FromMilliseconds(500),
                    timeout.Token)
                .ConfigureAwait(true);
        }
    }
    catch (OperationCanceledException)
        when (timeout.IsCancellationRequested)
    {
        // Report the last observed broker state below.
    }

    throw new TimeoutException(
        "Kafka consumers did not become ready. " +
        lastObservation);
}

}
