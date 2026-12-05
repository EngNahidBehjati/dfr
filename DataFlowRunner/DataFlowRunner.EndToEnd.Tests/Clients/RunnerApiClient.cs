using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DataFlowRunner.EndToEnd.Tests.Contracts;

namespace DataFlowRunner.EndToEnd.Tests.Clients;

internal sealed class RunnerApiClient
{
    private readonly HttpClient _httpClient;

    public RunnerApiClient(HttpClient httpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);

        _httpClient = httpClient;
    }

    public Task<HttpResponseMessage> RunAsync(
        Guid executionId,
        long version,
        JsonElement requestBody,
        CancellationToken cancellationToken = default)
    {
        string formattedVersion =
            version.ToString(CultureInfo.InvariantCulture);

        string url =
            $"{ExecutionPath(executionId)}/run" +
            $"?dataFlowVersion={formattedVersion}";

        return _httpClient.PostAsJsonAsync(
            url,
            requestBody,
            cancellationToken);
    }

    public Task<NodeStatesResponse> GetNodeStatesAsync(
        Guid executionId,
        CancellationToken cancellationToken = default)
    {
        return GetResponseAsync<NodeStatesResponse>(
            $"{ExecutionPath(executionId)}/node-states",
            cancellationToken);
    }

    public Task<ExecutionStateResponse> GetExecutionStateAsync(
        Guid executionId,
        CancellationToken cancellationToken = default)
    {
        return GetResponseAsync<ExecutionStateResponse>(
            $"{ExecutionPath(executionId)}/execution-state",
            cancellationToken);
    }

    private async Task<T> GetResponseAsync<T>(
        string url,
        CancellationToken cancellationToken)
        where T : class
    {
        using HttpResponseMessage response =
            await _httpClient.GetAsync(
                url,
                cancellationToken);

        if (response.StatusCode != HttpStatusCode.OK)
        {
            string responseBody =
                await response.Content.ReadAsStringAsync(
                    cancellationToken);

            throw new HttpRequestException(
                $"GET {url} failed. " +
                $"Expected 200 OK, " +
                $"received {(int)response.StatusCode}. " +
                $"Response: {responseBody}",
                null,
                response.StatusCode);
        }

        T? result =
            await response.Content.ReadFromJsonAsync<T>(
                cancellationToken: cancellationToken);

        return result ?? throw new InvalidDataException(
            $"GET {url} returned a null JSON response.");
    }

    private static string ExecutionPath(Guid executionId)
    {
        return $"api/data-flow-executions/{executionId:D}";
    }
}
