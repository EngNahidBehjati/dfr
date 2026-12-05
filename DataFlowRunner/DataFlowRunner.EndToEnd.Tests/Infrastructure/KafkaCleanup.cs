using Confluent.Kafka;
using Confluent.Kafka.Admin;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal static class KafkaCleanup
{
    public static async Task DeleteAsync(
        TestSettings settings,
        IReadOnlyCollection<string> consumerGroups)
    {
        using var admin = new AdminClientBuilder(
            new AdminClientConfig
            {
                BootstrapServers =
                    settings.KafkaBootstrapServer
            })
            .Build();

        var errors = new List<Exception>();

        try
        {
            await DeleteConsumerGroupsAsync(
                admin,
                consumerGroups);
        }
        catch (Exception exception)
        {
            errors.Add(exception);
        }

        try
        {
            await DeleteTopicsAsync(
                admin,
                settings);
        }
        catch (Exception exception)
        {
            errors.Add(exception);
        }

        if (errors.Count > 0)
        {
            throw new AggregateException(
                $"Kafka cleanup failed. " +
                $"Topic prefix: {settings.KafkaTopicPrefix}",
                errors);
        }
    }

    private static async Task DeleteConsumerGroupsAsync(
        IAdminClient admin,
        IReadOnlyCollection<string> consumerGroups)
    {
        if (consumerGroups.Count == 0)
        {
            return;
        }

        string[] groups = consumerGroups.ToArray();

        await Eventually.UntilAsync(
            observe: async token =>
            {
                try
                {
                    await admin.DeleteGroupsAsync(
                            groups,
                            new DeleteGroupsOptions
                            {
                                RequestTimeout =
                                    TimeSpan.FromSeconds(5)
                            })
                        .WaitAsync(token);

                    return "Deleted";
                }
                catch (DeleteGroupsException exception)
                    when (exception.Results.All(result =>
                        !result.Error.IsError ||

                        result.Error.Code ==
                            ErrorCode.GroupIdNotFound ||

                        result.Error.Code ==
                            ErrorCode.NonEmptyGroup))
                {
                    bool stillActive =
                        exception.Results.Any(result =>
                            result.Error.Code ==
                                ErrorCode.NonEmptyGroup);

                    return stillActive
                        ? "Waiting for consumers to leave."
                        : "Deleted";
                }
            },

            condition: result => result == "Deleted",

            description:
                $"Delete consumer groups: " +
                $"{string.Join(", ", groups)}",

            timeout: TimeSpan.FromSeconds(60),

            pollingInterval: TimeSpan.FromSeconds(1));
    }

    private static async Task DeleteTopicsAsync(
        IAdminClient admin,
        TestSettings settings)
    {
        string[] suffixes =
        [
            "dataflow-command",
            "dataflow-report",
            "dataflow-management-command",
            "retry-execution",
            "pipeline-changes"
        ];

        string[] topics = suffixes
            .Select(suffix =>
                settings.KafkaTopicPrefix + suffix)
            .ToArray();

        try
        {
            await admin.DeleteTopicsAsync(
                topics,
                new DeleteTopicsOptions
                {
                    RequestTimeout =
                        TimeSpan.FromSeconds(10)
                });
        }
        catch (DeleteTopicsException exception)
            when (exception.Results.All(result =>
                !result.Error.IsError ||

                result.Error.Code ==
                    ErrorCode.UnknownTopicOrPart))
        {
            // Missing topics require no further cleanup.
        }
    }
}
