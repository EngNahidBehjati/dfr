using System.Net;
using Confluent.Kafka;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal static class EnvironmentReadiness
{
    private sealed record Observation(
        string Builder,
        string Executor,
        string Runner,
        bool JournalAvailable,
        KafkaReadiness.Observation Kafka)
    {
        public bool IsReady =>
            Builder == "Ready" &&
            Executor == "Ready" &&
            Runner == "Ready" &&
            JournalAvailable &&
            Kafka.IsReady;
    }

    public static async Task WaitAsync(
        TestEnvironment environment,
        CancellationToken cancellationToken = default)
    {
        TestSettings settings = environment.Settings;

        using var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false
        };

        using var httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(3)
        };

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
                environment.EnsureProcessesRunning();

                string builder = await ProbeAsync(
                    httpClient,
                    new Uri(
                        settings.BuilderBaseAddress,
                        "actuator/health"),
                    HttpStatusCode.OK,
                    token);

                string executor = await ProbeAsync(
                    httpClient,
                    new Uri(
                        settings.ExecutorControlBaseAddress,
                        "test/health"),
                    HttpStatusCode.NoContent,
                    token);

                string runner = await ProbeAsync(
                    httpClient,
                    new Uri(
                        settings.RunnerBaseAddress,
                        "api/health"),
                    HttpStatusCode.OK,
                    token);

                bool journalAvailable =
                    File.Exists(settings.JournalPath);

                var kafka = new KafkaReadiness.Observation(
                    false,
                    false,
                    "Waiting for HTTP services and journal.");

                if (builder == "Ready" &&
                    executor == "Ready" &&
                    runner == "Ready" &&
                    journalAvailable)
                {
                    kafka = await KafkaReadiness.ObserveAsync(
                        admin,
                        environment,
                        token);
                }

                environment.EnsureProcessesRunning();

                return new Observation(
                    builder,
                    executor,
                    runner,
                    journalAvailable,
                    kafka);
            },

            condition: observation =>
                observation.IsReady,

            description:
                $"E2E environment {settings.RunId} " +
                $"must become ready. " +
                $"Artifacts: {settings.ArtifactDirectory}",

            timeout: settings.StartupTimeout,

            pollingInterval: settings.PollingInterval,

            cancellationToken: cancellationToken);
    }

    private static async Task<string> ProbeAsync(
        HttpClient client,
        Uri address,
        HttpStatusCode expectedStatus,
        CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(
                address,
                cancellationToken);

            if (response.StatusCode == expectedStatus)
            {
                return "Ready";
            }

            string body =
                await response.Content.ReadAsStringAsync(
                    cancellationToken);

            if (response.StatusCode ==
                HttpStatusCode.ServiceUnavailable)
            {
                return $"Not ready: 503. {body}";
            }

            throw new HttpRequestException(
                $"Unexpected health response from {address}. " +
                $"Expected {(int)expectedStatus}, " +
                $"received {(int)response.StatusCode}. " +
                $"Body: {body}",
                null,
                response.StatusCode);
        }
        catch (HttpRequestException exception)
            when (exception.HttpRequestError ==
                  HttpRequestError.ConnectionError)
        {
            return $"Connection unavailable: " +
                   exception.Message;
        }
        catch (OperationCanceledException)
            when (!cancellationToken.IsCancellationRequested)
        {
            return $"Health request timed out: {address}";
        }
    }
}
