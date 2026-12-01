using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DataFlowBuilder.Mock.Tests;

public sealed class DynamicParametersApiTests
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string PipelineId =
        "10000000-0000-4000-8000-000000000001";

    private const string VariablesUrl =
        "/api/v1/pipelines/" +
        PipelineId +
        "/simple-variables";

    private static readonly Guid SourceNodeId =
        new("20000000-0000-4000-8000-000000000001");

    private static readonly Guid DestinationNodeId =
        new("20000000-0000-4000-8000-000000000002");

    private static readonly Guid UnknownNodeId =
        new("90000000-0000-4000-8000-000000000001");

    private readonly WebApplicationFactory<Program> _factory;

    public DynamicParametersApiTests(
        WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetVariables_ShouldReturnParameterDefinitions(
        bool includeSourceNode)
    {
        // Arrange
        using var client = _factory.CreateClient();

        var nodeIds = includeSourceNode
            ? new[] { SourceNodeId, DestinationNodeId }
            : new[] { DestinationNodeId };

        // Act
        using var response = await PostVariablesAsync(
            client,
            VariablesUrl,
            nodeIds);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(
            "application/json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var node = Assert.Single(
            document.RootElement
                .GetProperty("pluginVariablesMap")
                .EnumerateArray());

        Assert.Equal(
            DestinationNodeId,
            node.GetProperty("pluginId").GetGuid());

        var variables = node
            .GetProperty("variablesList")
            .EnumerateArray()
            .ToDictionary(
                variable => variable.GetProperty("name").GetString()!);

        Assert.Equal(2, variables.Count);

        var age = variables["minimum_age"];

        AssertParameter(
            age,
            "60000000-0000-4000-8000-000000000001",
            "minimum_age",
            "INTEGER",
            required: true,
            isList: false);

        Assert.Equal(
            JsonValueKind.Null,
            age.GetProperty("defaultValue").ValueKind);

        var countries = variables["countries"];

        AssertParameter(
            countries,
            "60000000-0000-4000-8000-000000000002",
            "countries",
            "TEXT",
            required: false,
            isList: true);

        var defaultValue =
            countries.GetProperty("defaultValue");

        Assert.Equal(
            JsonValueKind.Array,
            defaultValue.ValueKind);

        Assert.Equal(
            new[] { "Germany", "France" },
            defaultValue.EnumerateArray()
                .Select(value => value.GetString())
                .ToArray());
    }

    [Fact]
    public async Task GetVariables_ShouldReturnEmptyMap_WhenNodeHasNoVariables()
    {
        using var client = _factory.CreateClient();

        using var response = await PostVariablesAsync(
            client,
            VariablesUrl,
            SourceNodeId);

        await AssertEmptyMapAsync(response);
    }

    [Fact]
    public async Task GetVariables_ShouldReturnEmptyMap_WhenNoNodesRequested()
    {
        using var client = _factory.CreateClient();

        using var response = await PostVariablesAsync(
            client,
            VariablesUrl);

        await AssertEmptyMapAsync(response);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("invalid-guid")]
    public async Task GetVariables_ShouldReturnNotFound_WhenPipelineIsInvalid(
        string pipelineId)
    {
        using var client = _factory.CreateClient();

        using var response = await PostVariablesAsync(
            client,
            $"/api/v1/pipelines/{pipelineId}/simple-variables",
            DestinationNodeId);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetVariables_ShouldRejectRequest_WhenNodeIsUnknown(
        bool includeKnownNode)
    {
        using var client = _factory.CreateClient();

        var nodeIds = includeKnownNode
            ? new[] { DestinationNodeId, UnknownNodeId }
            : new[] { UnknownNodeId };

        using var response = await PostVariablesAsync(
            client,
            VariablesUrl,
            nodeIds);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            "Node not found.",
            document.RootElement
                .GetProperty("message")
                .GetString());

        Assert.False(
            document.RootElement.TryGetProperty(
                "pluginVariablesMap",
                out _));
    }

    [Fact]
    public async Task GetVariables_ShouldReturnBadRequest_WhenNodeIsDuplicated()
    {
        using var client = _factory.CreateClient();

        using var response = await PostVariablesAsync(
            client,
            VariablesUrl,
            DestinationNodeId,
            DestinationNodeId);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            "Duplicate pluginId.",
            document.RootElement
                .GetProperty("message")
                .GetString());
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"pluginIdList\":null}")]
    [InlineData("{\"pluginIdList\":{}}")]
    [InlineData("{\"pluginIdList\":[null]}")]
    [InlineData("{\"pluginIdList\":[\"invalid-guid\"]}")]
    [InlineData("""
        {"pluginIdList":["00000000-0000-0000-0000-000000000000"]}
        """)]
    [InlineData("{\"pluginIdList\":[1]}")]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("{")]
    public async Task GetVariables_ShouldReturnBadRequest_WhenBodyIsInvalid(
        string body)
    {
        using var client = _factory.CreateClient();

        using var content = new StringContent(
            body,
            Encoding.UTF8,
            "application/json");

        using var response = await client.PostAsync(
            VariablesUrl,
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task GetVariables_ShouldReturnUnsupportedMediaType_WhenContentTypeIsInvalid()
    {
        using var client = _factory.CreateClient();

        using var content = new StringContent(
            "<request />",
            Encoding.UTF8,
            "application/xml");

        using var response = await client.PostAsync(
            VariablesUrl,
            content);

        Assert.Equal(
            HttpStatusCode.UnsupportedMediaType,
            response.StatusCode);
    }

    private static Task<HttpResponseMessage> PostVariablesAsync(
        HttpClient client,
        string url,
        params Guid[] nodeIds)
    {
        return client.PostAsJsonAsync(
            url,
            new
            {
                pluginIdList = nodeIds
            });
    }

    private static async Task AssertEmptyMapAsync(
        HttpResponseMessage response)
    {
        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var content = await response.Content
            .ReadAsStringAsync()
            .ConfigureAwait(true);

        using var document = JsonDocument.Parse(content);

        Assert.Empty(
            document.RootElement
                .GetProperty("pluginVariablesMap")
                .EnumerateArray());
    }

    private static void AssertParameter(
        JsonElement parameter,
        string expectedId,
        string expectedName,
        string expectedDataType,
        bool required,
        bool isList)
    {
        Assert.Equal(
            expectedId,
            parameter.GetProperty("id").GetString());

        Assert.Equal(
            expectedName,
            parameter.GetProperty("name").GetString());

        Assert.Equal(
            expectedDataType,
            parameter.GetProperty("dataType").GetString());

        Assert.Equal(
            required,
            parameter.GetProperty("required").GetBoolean());

        Assert.Equal(
            isList,
            parameter.GetProperty("list").GetBoolean());

        Assert.False(
            parameter.TryGetProperty("isList", out _));
    }
}
