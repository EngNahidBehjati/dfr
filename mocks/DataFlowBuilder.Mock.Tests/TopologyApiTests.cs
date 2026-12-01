using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DataFlowBuilder.Mock.Tests;

public sealed class TopologyApiTests
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string TopologyUrl =
        "/api/v2/pipelines/" +
        "10000000-0000-4000-8000-000000000001/topology";

    private readonly WebApplicationFactory<Program> _factory;

    public TopologyApiTests(
        WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("")]
    [InlineData("?version=1")]
    public async Task GetTopology_ShouldReturnValidGraph(
        string query)
    {
        // Arrange
        using var client = _factory.CreateClient();

        // Act
        using var response = await client.GetAsync(
            TopologyUrl + query);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(
            "application/json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var root = document.RootElement;
        var topology = root.GetProperty("topology");
        var plugins = topology.GetProperty("plugins");
        var links = topology.GetProperty("links");

        Assert.Equal(1L, root.GetProperty("version").GetInt64());

        Assert.Equal(2, plugins.GetArrayLength());

        var source = plugins[0];
        var destination = plugins[1];

        var sourcePort = Assert.Single(
            source.GetProperty("ports").EnumerateArray());

        var destinationPort = Assert.Single(
            destination.GetProperty("ports").EnumerateArray());

        var link = Assert.Single(links.EnumerateArray());

        Assert.Equal(
            "Out",
            sourcePort.GetProperty("type").GetString());

        Assert.Equal(
            "In",
            destinationPort.GetProperty("type").GetString());

        Assert.Equal(
            source.GetProperty("id").GetGuid(),
            link.GetProperty("fromPlugin").GetGuid());

        Assert.Equal(
            destination.GetProperty("id").GetGuid(),
            link.GetProperty("toPlugin").GetGuid());

        Assert.Equal(
            sourcePort.GetProperty("id").GetGuid(),
            link.GetProperty("from").GetGuid());

        Assert.Equal(
            destinationPort.GetProperty("id").GetGuid(),
            link.GetProperty("to").GetGuid());

        Assert.Equal(
            "PROCESSOR_LIST",
            topology.GetProperty("dataDestination")
                .GetProperty("type").GetString());

        Assert.Equal(
            "PIPELINE_EXECUTOR",
            topology.GetProperty("executionSettings")
                .GetProperty("type").GetString());
        Assert.Equal(10L, source.GetProperty("version").GetInt64());

        Assert.Equal(20L, destination.GetProperty("version").GetInt64());

        Assert.Equal("Default", source.GetProperty("type").GetString());

        Assert.Equal("Default", destination.GetProperty("type").GetString());

        Assert.NotEqual(
            source.GetProperty("id").GetGuid(),
            destination.GetProperty("id").GetGuid());

        Assert.NotEqual(
            sourcePort.GetProperty("id").GetGuid(),
            destinationPort.GetProperty("id").GetGuid());

        Assert.NotEqual(
            Guid.Empty,
            link.GetProperty("id").GetGuid());

        Assert.Equal(
            Guid.Parse("50000000-0000-4000-8000-000000000001"),
            topology.GetProperty("dataDestination")
                .GetProperty("processorId").GetGuid());

        Assert.Equal(
            JsonValueKind.Null,
            topology.GetProperty("executionSettings")
                .GetProperty("executorId").ValueKind);
    }

    [Fact]
    public async Task GetTopology_ShouldReturnNotFound_WhenPipelineIsUnknown()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            $"/api/v2/pipelines/{Guid.Empty}/topology");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Theory]
    [InlineData("999")]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task GetTopology_ShouldReturnNotFound_WhenVersionIsUnknown(
        string version)
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            $"{TopologyUrl}?version={version}");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task GetTopology_ShouldReturnBadRequest_WhenVersionIsNotNumeric()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            TopologyUrl + "?version=invalid");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task GetTopology_ShouldReturnNotFound_WhenPipelineIdIsInvalid()
    {
        using var client = _factory.CreateClient();

        using var response = await client.GetAsync(
            "/api/v2/pipelines/invalid-guid/topology");

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }
}
