using Confluent.Kafka;
using Confluent.Kafka.Admin;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal static class KafkaReadiness
{
    private static readonly TimeSpan RequestTimeout =
        TimeSpan.FromSeconds(5);

    internal sealed record Observation(
        bool ExecutorReady,
        bool RunnerReady,
        string Details)
    {
        public bool IsReady =>
            ExecutorReady && RunnerReady;
    }

    public static async Task<Observation> ObserveAsync(
    IAdminClient admin,
    TestEnvironment environment,
    CancellationToken cancellationToken)
    {
        TestSettings settings = environment.Settings;
	try
        {
            var groups = await admin
                .ListConsumerGroupsAsync(
                    new ListConsumerGroupsOptions
                    {
                        RequestTimeout = RequestTimeout
                    })
                .WaitAsync(cancellationToken);

string[] relevantGroups = groups.Valid
    .Where(group =>
        group.GroupId ==
            settings.ExecutorConsumerGroupId ||

        group.GroupId.StartsWith(
            "dataflow-report-consumer-",
            StringComparison.Ordinal) ||

        group.GroupId.StartsWith(
            "dataflow-changes-consumer-",
            StringComparison.Ordinal))
    .Select(group => group.GroupId)
    .Distinct()
    .ToArray();
            if (relevantGroups.Length == 0)
            {
                return new Observation(
                    false,
                    false,
                    "No relevant consumer groups found.");
            }

            var descriptions = await admin
                .DescribeConsumerGroupsAsync(
                    relevantGroups,
                    new DescribeConsumerGroupsOptions
                    {
                        RequestTimeout = RequestTimeout
                    })
                .WaitAsync(cancellationToken);

            var consumers =
                descriptions.ConsumerGroupDescriptions;

            string commandTopic =
                settings.KafkaTopicPrefix +
                "dataflow-command";

            string reportTopic =
                settings.KafkaTopicPrefix +
                "dataflow-report";

        string changesTopic =
    settings.KafkaTopicPrefix +
    "pipeline-changes";

bool executorReady = consumers.Any(group =>
    group.GroupId ==
        settings.ExecutorConsumerGroupId &&
    HasAssignment(group, commandTopic));

var reportGroups = consumers
    .Where(group =>
        group.GroupId.StartsWith(
            "dataflow-report-consumer-",
            StringComparison.Ordinal) &&
        HasAssignment(group, reportTopic))
    .ToArray();

var changesGroups = consumers
    .Where(group =>
        group.GroupId.StartsWith(
            "dataflow-changes-consumer-",
            StringComparison.Ordinal) &&
        HasAssignment(group, changesTopic))
    .ToArray();

foreach (var group in reportGroups.Concat(changesGroups))
{
    environment.RegisterOwnedConsumerGroup(
        group.GroupId);
}

bool runnerReady =
    reportGroups.Length == 1 &&
    changesGroups.Length == 1;

return new Observation(
    executorReady,
    runnerReady,
    $"Executor ready: {executorReady}; " +
    $"Report groups: {reportGroups.Length}; " +
    $"Changes groups: {changesGroups.Length}; " +
    $"Observed groups: {string.Join(", ", relevantGroups)}");
	
	}
        catch (KafkaException exception)
            when (!exception.Error.IsFatal)
        {
            return new Observation(
                false,
                false,
                exception.Message);
        }
    }

    private static bool HasAssignment(
        ConsumerGroupDescription group,
        string topic)
    {
        return !group.Error.IsError &&

               group.State ==
                   ConsumerGroupState.Stable &&

               group.Members.Any(member =>
                   member.Assignment is not null &&

                   member.Assignment.TopicPartitions.Any(
                       partition =>
                           partition.Topic == topic &&
                           partition.Partition.Value == 0));
    }
}
