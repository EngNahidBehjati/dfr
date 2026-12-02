using Confluent.Kafka;
using JasperFx.Resources;
using Microsoft.Extensions.Configuration;
using NodeExecutorEngine.Mock.Configuration;
using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Handlers;
using NodeExecutorEngine.Mock.Simulation;
using Wolverine;
using Wolverine.Kafka;

namespace NodeExecutorEngine.Mock.Messaging;

internal static class KafkaMessaging
{
    internal static void Configure(WolverineOptions options, KafkaSettings settings, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(configuration);

        options.Discovery.DisableConventionalDiscovery();
        options.Discovery.IncludeType<ExecutionHandlers>();
        options.Discovery.IncludeType<QueryHandlers>();
        bool managementEnabled = bool.Parse(configuration["MockExecutor:EnableManagementHandlers"] ?? "true");
        if (managementEnabled) options.Discovery.IncludeType<ManagementHandlers>();

        var security = configuration.GetSection("AppSettings:Kafka:Security");
        var kafka = options.UseKafka(settings.BootstrapServer)
            .ConfigureClient(client => ConfigureSecurity(client, security))
            .ConfigureProducers(producer =>
            {
                producer.CompressionType = CompressionType.Gzip;
                producer.MessageMaxBytes = 10_000_000;
            });
        if (bool.Parse(configuration["AppSettings:Kafka:AutoProvision"] ?? "true"))
        {
            kafka.AutoProvision();
            options.Services.AddResourceSetupOnStartup();
        }

        Listen(options, settings.CommandTopic, settings, security);
        if (managementEnabled)
        {
            Listen(options, settings.TopicPrefix + "dataflow-management-command", settings, security);
            Listen(options, settings.TopicPrefix + "retry-execution", settings, security);
        }
        options.PublishMessage<ReportPlan>().ToLocalQueue("mock-executor-completion");
        options.PublishMessage<DataFlowExecutionInitializedReport>().ToKafkaTopic(settings.ReportTopic);
        options.PublishMessage<NodeExecutionSucceededReport>().ToKafkaTopic(settings.ReportTopic);
        options.PublishMessage<NodeExecutionFailedReport>().ToKafkaTopic(settings.ReportTopic);
        options.PublishMessage<NodeExecutionCanceledReport>().ToKafkaTopic(settings.ReportTopic);
        options.PublishMessage<GraphInitializationNotRequestedReport>().ToKafkaTopic(settings.ReportTopic);
        // Request/reply reports use the original sender's Wolverine reply address instead.
    }

    private static void Listen(WolverineOptions options, string topic, KafkaSettings settings, IConfiguration security)
    {
        options.ListenToKafkaTopic(topic).ProcessInline().ConfigureConsumer(consumer =>
        {
            // Wolverine 5.9.1 per-topic configuration replaces the transport consumer config.
            ConfigureSecurity(consumer, security);
            consumer.BootstrapServers = settings.BootstrapServer;
            consumer.GroupId = settings.ConsumerGroupId;
            consumer.AutoOffsetReset = AutoOffsetReset.Earliest;
        });
    }

    private static void ConfigureSecurity(ClientConfig client, IConfiguration security)
    {
        if (security["Protocol"] is { Length: > 0 } protocol)
            client.SecurityProtocol = ParseEnum<SecurityProtocol>(protocol);
        if (security["SaslMechanism"] is { Length: > 0 } mechanism)
            client.SaslMechanism = ParseEnum<SaslMechanism>(mechanism);
        if (security["SaslUsername"] is { } username) client.SaslUsername = username;
        if (security["SaslPassword"] is { } password) client.SaslPassword = password;
        if (security["SslCaLocation"] is { } ca) client.SslCaLocation = ca;
        if (security["SslCertificateLocation"] is { } certificate) client.SslCertificateLocation = certificate;
        if (security["SslKeyLocation"] is { } key) client.SslKeyLocation = key;
        if (security["SslKeyPassword"] is { } keyPassword) client.SslKeyPassword = keyPassword;
    }

    private static T ParseEnum<T>(string value) where T : struct, Enum =>
        Enum.TryParse<T>(value, true, out var result) && Enum.IsDefined(result)
            ? result : throw new InvalidOperationException($"Invalid Kafka {typeof(T).Name}: {value}.");
}
