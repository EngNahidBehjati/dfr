namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal sealed class TestEnvironment : IAsyncDisposable
{
    private readonly List<ManagedProcess> _processes = new();
    private readonly HashSet<string> _ownedConsumerGroups =
    new(StringComparer.Ordinal);

private FileStream? _lease;

private bool _kafkaResourcesMayExist;

    private bool _disposed;

    public TestSettings Settings { get; }
    public IReadOnlyCollection<string> OwnedConsumerGroups =>
    _ownedConsumerGroups.ToArray();

private TestEnvironment(TestSettings settings)
{
    Settings = settings;

    _ownedConsumerGroups.Add(
        settings.ExecutorConsumerGroupId);
}
    public static async Task<TestEnvironment> LaunchAsync(
        TestSettings settings,
        Guid executionId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var environment = new TestEnvironment(settings);

        try
        {
		cancellationToken.ThrowIfCancellationRequested();

environment._lease =
    EnvironmentLease.Acquire(settings);
            Directory.CreateDirectory(
                settings.ArtifactDirectory);

            cancellationToken.ThrowIfCancellationRequested();

            environment.StartService(
                name: "builder",
                binaryDirectory: "builder",
                assemblyName: "DataFlowBuilder.Mock.dll",
                configuration:
                    settings.GetBuilderEnvironment());

            cancellationToken.ThrowIfCancellationRequested();
	    environment._kafkaResourcesMayExist = true;

            environment.StartService(
                name: "executor",
                binaryDirectory: "executor",
                assemblyName: "NodeExecutorEngine.Mock.dll",
                configuration:
                    settings.GetExecutorEnvironment(executionId));

            cancellationToken.ThrowIfCancellationRequested();

            environment.StartService(
                name: "runner",
                binaryDirectory: "runner",
                assemblyName: "DataFlowRunner.dll",
                configuration:
                    settings.GetRunnerEnvironment());

            environment.EnsureProcessesRunning();

await EnvironmentReadiness.WaitAsync(
    environment,
    cancellationToken);

cancellationToken.ThrowIfCancellationRequested();

return environment;
	
	}
        catch (Exception startupException)
        {
            try
            {
                await environment.DisposeAsync();
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException(
                    "Environment startup and cleanup failed.",
                    startupException,
                    cleanupException);
            }

            throw;
        }
    }

    private void StartService(
        string name,
        string binaryDirectory,
        string assemblyName,
        IReadOnlyDictionary<string, string> configuration)
    {
        string assemblyPath = Path.Combine(
            Settings.BinariesDirectory,
            binaryDirectory,
            assemblyName);

        var process = ManagedProcess.Start(
            name,
            assemblyPath,
            configuration,
            Settings.ArtifactDirectory,
            Settings.ProcessShutdownTimeout);

        _processes.Add(process);
    }

    public void EnsureProcessesRunning()
    {
        foreach (var process in _processes)
        {
            process.EnsureRunning();
        }
    }


internal void RegisterOwnedConsumerGroup(
    string consumerGroupId)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(
        consumerGroupId);

    _ownedConsumerGroups.Add(consumerGroupId);
}


public async ValueTask DisposeAsync()
{
    if (_disposed)
    {
        return;
    }

    _disposed = true;

    var errors = new List<Exception>();

    try
    {
        for (int i = _processes.Count - 1; i >= 0; i--)
        {
            try
            {
                await _processes[i].DisposeAsync();
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }

        _processes.Clear();

        if (_kafkaResourcesMayExist &&
            errors.Count == 0)
        {
            try
            {
                await KafkaCleanup.DeleteAsync(
                    Settings,
                    _ownedConsumerGroups);
            }
            catch (Exception exception)
            {
                errors.Add(exception);
            }
        }
    }
    finally
    {
        _lease?.Dispose();
    }

    if (errors.Count > 0)
    {
        throw new AggregateException(
            $"Environment cleanup failed. " +
            $"Artifacts: {Settings.ArtifactDirectory}",
            errors);
    }
}

}
