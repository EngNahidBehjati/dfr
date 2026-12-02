using JasperFx.Resources;
using NodeExecutorEngine.Mock.Configuration;
using NodeExecutorEngine.Mock.Contracts;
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

        options.UseKafka(settings.BootstrapServer)
            .AutoProvision();

        options.Services.AddResourceSetupOnStartup();

        options.PublishMessage<DataFlowExecutionInitializedReport>()
            .ToKafkaTopic(settings.ReportTopic);
    }
}
