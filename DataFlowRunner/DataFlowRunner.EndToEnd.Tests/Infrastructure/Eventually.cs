using System.Text.Json;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal static class Eventually
{
    public static async Task<T> UntilAsync<T>(
        Func<CancellationToken, Task<T>> observe,
        Func<T, bool> condition,
        string description,
        TimeSpan timeout,
        TimeSpan pollingInterval,
        CancellationToken cancellationToken = default)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(observe);
        ArgumentNullException.ThrowIfNull(condition);

        ArgumentException.ThrowIfNullOrWhiteSpace(description);

        if (timeout <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(timeout));
        }

        if (pollingInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pollingInterval));
        }

        using var timeoutSource =
            new CancellationTokenSource(timeout);

        using var linkedSource =
            CancellationTokenSource.CreateLinkedTokenSource(
                cancellationToken,
                timeoutSource.Token);

        CancellationToken token = linkedSource.Token;

        T? lastObservation = null;

        int attempts = 0;

        try
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();

                attempts++;

                lastObservation = await observe(token);

                token.ThrowIfCancellationRequested();

                if (condition(lastObservation))
                {
                    return lastObservation;
                }

                await Task.Delay(pollingInterval, token);
            }
        }
        catch (OperationCanceledException exception)
            when (timeoutSource.IsCancellationRequested &&
                  !cancellationToken.IsCancellationRequested)
        {
            string observation = lastObservation is null
                ? "No observation was received."
                : JsonSerializer.Serialize(
                    lastObservation,
                    new JsonSerializerOptions
                    {
                        WriteIndented = true
                    });

            throw new TimeoutException(
                $"Condition was not satisfied within {timeout}.{Environment.NewLine}" +
                $"Expected: {description}{Environment.NewLine}" +
                $"Attempts: {attempts}{Environment.NewLine}" +
                $"Last observation:{Environment.NewLine}{observation}",
                exception);
        }
    }
}
