using Microsoft.Extensions.Configuration;

namespace NodeExecutorEngine.Mock.Configuration;

public sealed record KafkaSettings
{
    public required string BootstrapServer { get; init; }

    public required string TopicPrefix { get; init; }

    public required string ConsumerGroupId { get; init; }

    public string CommandTopic =>
        TopicPrefix + "dataflow-command";

    public string ReportTopic =>
        TopicPrefix + "dataflow-report";

    public static KafkaSettings FromConfiguration(
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var section =
            configuration.GetSection("AppSettings:Kafka");

        var bootstrapServer =
            section["BootstrapServer"];

        if (string.IsNullOrWhiteSpace(bootstrapServer))
        {
            throw new InvalidOperationException(
                "AppSettings:Kafka:BootstrapServer is required.");
        }

        var consumerGroupId =
            section["ConsumerGroupId"];

        if (string.IsNullOrWhiteSpace(consumerGroupId))
        {
            throw new InvalidOperationException(
                "AppSettings:Kafka:ConsumerGroupId is required.");
        }

        return new KafkaSettings
        {
            BootstrapServer = bootstrapServer,

            TopicPrefix =
                section["TopicPrefix"] ?? string.Empty,

            ConsumerGroupId = consumerGroupId
        };
    }
}
