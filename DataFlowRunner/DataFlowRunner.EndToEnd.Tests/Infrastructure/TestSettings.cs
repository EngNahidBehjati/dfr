using System.Globalization;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal sealed class TestSettings
{
    public string RepositoryRoot { get; }

    public string RunId { get; } =
        Guid.NewGuid().ToString("N");

    public string BinariesDirectory =>
    Path.Combine(
        RepositoryRoot,
        "artifacts",
        "e2e",
        "binaries");
    public TimeSpan ProcessShutdownTimeout { get; } =
    TimeSpan.FromSeconds(15);
    public Uri RunnerBaseAddress { get; } =
        new("http://127.0.0.1:5090/");

    public Uri BuilderBaseAddress { get; } =
        new("http://127.0.0.1:5091/");

    public Uri ExecutorControlBaseAddress { get; } =
        new("http://127.0.0.1:5092/");

    public string KafkaBootstrapServer { get; } =
        "127.0.0.1:9092";

    public string KafkaTopicPrefix =>
        $"dfr-e2e-{RunId}-";

    public string ExecutorConsumerGroupId =>
        $"{KafkaTopicPrefix}executor";

    public string ArtifactDirectory { get; }

    public string JournalPath =>
        Path.Combine(
            ArtifactDirectory,
            "executor.jsonl");

    public TimeSpan HttpTimeout { get; } =
        TimeSpan.FromSeconds(15);

    public TimeSpan StartupTimeout { get; } =
        TimeSpan.FromSeconds(180);

    public TimeSpan ObservationTimeout { get; } =
        TimeSpan.FromSeconds(30);

    public TimeSpan ScenarioTimeout { get; } =
        TimeSpan.FromSeconds(120);

    public TimeSpan PollingInterval { get; } =
        TimeSpan.FromMilliseconds(200);

    public TestSettings(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            repositoryRoot);

        RepositoryRoot = Path.GetFullPath(
            repositoryRoot);

        if (!File.Exists(
                Path.Combine(
                    RepositoryRoot,
                    "compose.yaml")))
        {
            throw new DirectoryNotFoundException(
                $"Invalid repository root: {RepositoryRoot}");
        }

        ArtifactDirectory = Path.Combine(
            Path.GetTempPath(),
            "dfr-e2e",
            RunId);
    }

    public IReadOnlyDictionary<string, string>
        GetRunnerEnvironment()
    {
        return new Dictionary<string, string>
        {
            ["DOTNET_ENVIRONMENT"] = "Production",

            ["ASPNETCORE_ENVIRONMENT"] = "Production",

            ["Kestrel__Endpoints__Http__Url"] =
                RunnerBaseAddress.AbsoluteUri,

            ["AppSettings__DataFlowBuilder__BaseUrl"] =
                BuilderBaseAddress.AbsoluteUri,

            ["AppSettings__Kafka__BootstrapServer"] =
                KafkaBootstrapServer,

            ["AppSettings__NodeExecutorEngine__DataFlowExecutionKafkaBootstrap"] =
                KafkaBootstrapServer,

            ["AppSettings__Kafka__TopicPrefix"] =
                KafkaTopicPrefix,

            ["AppSettings__AccessManagement__BaseUrl"] =
                "http://127.0.0.1:1",

            ["AppSettings__AccessManagement__EngineVersion"] =
                "test",

            ["AppSettings__AccessManagement__DiaTargetSystemId"] =
                "11111111-1111-4111-8111-111111111111",

            ["OpenTelemetry__Enabled"] =
                "false"
        };
    }

    public IReadOnlyDictionary<string, string>
        GetBuilderEnvironment()
    {
        return new Dictionary<string, string>
        {
            ["DOTNET_ENVIRONMENT"] =
                "Production",

            ["ASPNETCORE_ENVIRONMENT"] =
                "Production",

            ["ASPNETCORE_URLS"] =
                BuilderBaseAddress.AbsoluteUri
        };
    }

    public IReadOnlyDictionary<string, string>
        GetExecutorEnvironment(Guid executionId)
    {
        return new Dictionary<string, string>
        {
            ["DOTNET_ENVIRONMENT"] =
                "Production",

            ["ASPNETCORE_ENVIRONMENT"] =
                "Production",

            ["AppSettings__Kafka__BootstrapServer"] =
                KafkaBootstrapServer,

            ["AppSettings__Kafka__TopicPrefix"] =
                KafkaTopicPrefix,

            ["AppSettings__Kafka__ConsumerGroupId"] =
                ExecutorConsumerGroupId,

            ["MockExecutor__ControlPort"] =
                ExecutorControlBaseAddress.Port.ToString(
                    CultureInfo.InvariantCulture),

            ["MockExecutor__JournalPath"] =
                JournalPath,

            ["MockExecutor__Rules__0__GraphId"] =
                executionId.ToString("D"),

            ["MockExecutor__Rules__0__Operation"] =
                "Execute",

            ["MockExecutor__Rules__0__Outcome"] =
                "Success",

            ["MockExecutor__Rules__0__Delivery"] =
                "Hold"
        };
    }
}
