using Confluent.Kafka;
using JasperFx.Resources;
using NodeExecutorEngine.Mock.Configuration;
using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Handlers;
using Wolverine;
using Wolverine.Kafka;

namespace NodeExecutorEngine.Mock.Messaging;

internal static class KafkaMessaging
{
    internal static void Configure(
        WolverineOptions options,
        KafkaSettings settings)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(settings);

        options.Discovery.DisableConventionalDiscovery();

        options.Discovery
            .IncludeType<InitializeDataFlowExecutionHandler>();

        options.UseKafka(settings.BootstrapServer)
            .AutoProvision();

        options.Services.AddResourceSetupOnStartup();

        options.ListenToKafkaTopic(settings.CommandTopic)
            .ProcessInline()
            .ConfigureConsumer(consumer =>
            {
                consumer.BootstrapServers =
                    settings.BootstrapServer;

                consumer.GroupId =
                    settings.ConsumerGroupId;

                consumer.AutoOffsetReset =
                    AutoOffsetReset.Earliest;
            });

        options.PublishMessage<DataFlowExecutionInitializedReport>()
            .ToKafkaTopic(settings.ReportTopic);
    }
}
