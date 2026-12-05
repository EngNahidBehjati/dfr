using System.Net;

namespace DataFlowRunner.EndToEnd.Tests.Clients;

internal sealed class ExecutorControlClient
{
    private readonly HttpClient _httpClient;

    public ExecutorControlClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        _httpClient = httpClient;
    }

    public async Task CompleteNodeAsync(
        Guid executionId,
        Guid nodeId,
        CancellationToken cancellationToken = default)
    {
        string url =
            $"test/executions/{executionId:D}" +
            $"/nodes/{nodeId:D}/complete";

        using HttpResponseMessage response =
            await _httpClient.PostAsync(
                url,
                content: null,
                cancellationToken: cancellationToken);

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return;
        }

        string responseBody =
            await response.Content.ReadAsStringAsync(
                cancellationToken);

        throw new HttpRequestException(
            $"POST {url} failed. " +
            $"Expected 204 No Content, " +
            $"received {(int)response.StatusCode}. " +
            $"Response: {responseBody}",
            null,
            response.StatusCode);
    }
}
