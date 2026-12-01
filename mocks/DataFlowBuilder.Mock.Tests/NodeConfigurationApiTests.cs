using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace DataFlowBuilder.Mock.Tests;

public sealed class NodeConfigurationApiTests
    : IClassFixture<WebApplicationFactory<Program>>
{
    private const string ConfigUrl =
        "/api/v1/state/" +
        "10000000-0000-4000-8000-000000000001/config";

    private static readonly Guid SourceNodeId =
        new("20000000-0000-4000-8000-000000000001");

    private static readonly Guid DestinationNodeId =
        new("20000000-0000-4000-8000-000000000002");

    private readonly WebApplicationFactory<Program> _factory;

    public NodeConfigurationApiTests(
        WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task GetConfigs_ShouldReturnRequestedConfigurations()
    {
        using var client = _factory.CreateClient();

        var request = CreateRequest(
            (SourceNodeId, null),
            (DestinationNodeId, null));

        using var response = await client.PostAsJsonAsync(
            ConfigUrl,
            request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(
            "application/json",
            response.Content.Headers.ContentType?.MediaType);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var configs = document.RootElement
            .GetProperty("exeConfigList");

        Assert.Equal(2, configs.GetArrayLength());

        AssertConfig(configs[0], SourceNodeId, "10");

        AssertConfig(configs[1], DestinationNodeId, "20");
        var sourceConfig =
            AssertConfig(configs[0], SourceNodeId, "10");

        var destinationConfig =
            AssertConfig(configs[1], DestinationNodeId, "20");

        AssertSourceNodeConfig(sourceConfig);

        Assert.Empty(destinationConfig.EnumerateObject());
    }

    [Fact]
    public async Task GetConfigs_ShouldReturnOnlyRequestedNode()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            ConfigUrl,
            CreateRequest((DestinationNodeId, "20")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var config = Assert.Single(
            document.RootElement
                .GetProperty("exeConfigList")
                .EnumerateArray());

        AssertConfig(config, DestinationNodeId, "20");
        var executionConfig =
            AssertConfig(config, DestinationNodeId, "20");

        Assert.Empty(executionConfig.EnumerateObject());
    }

    [Fact]
    public async Task GetConfigs_ShouldReturnEmptyList_WhenNoNodesRequested()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            ConfigUrl,
            CreateRequest());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            0,
            document.RootElement
                .GetProperty("exeConfigList")
                .GetArrayLength());
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("invalid-guid")]
    public async Task GetConfigs_ShouldReturnNotFound_WhenPipelineIsInvalid(
        string pipelineId)
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            $"/api/v1/state/{pipelineId}/config",
            CreateRequest((SourceNodeId, null)));

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task GetConfigs_ShouldReturnNotFound_WhenNodeIsUnknown()
    {
        using var client = _factory.CreateClient();

        var unknownNodeId = Guid.Parse(
            "90000000-0000-4000-8000-000000000001");

        using var response = await client.PostAsJsonAsync(
            ConfigUrl,
            CreateRequest((unknownNodeId, null)));

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task GetConfigs_ShouldReturnNotFound_WhenVersionIsUnknown()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            ConfigUrl,
            CreateRequest((SourceNodeId, "999")));

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task GetConfigs_ShouldReturnBadRequest_WhenNodeIsDuplicated()
    {
        using var client = _factory.CreateClient();

        using var response = await client.PostAsJsonAsync(
            ConfigUrl,
            CreateRequest(
                (SourceNodeId, null),
                (SourceNodeId, null)));

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"configVersionList\":null}")]
    [InlineData("{\"configVersionList\":[null]}")]
    [InlineData("{\"configVersionList\":[{}]}")]
    [InlineData("{")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"configVersionList\":{}}")]
    [InlineData("""
        {"configVersionList":[{"pluginId":"invalid-guid"}]}
        """)]
    [InlineData("""
        {"configVersionList":[{"pluginId":"00000000-0000-0000-0000-000000000000"}]}
        """)]
    [InlineData("""
        {"configVersionList":[{"pluginId":"20000000-0000-4000-8000-000000000001","version":10}]}
        """)]
    public async Task GetConfigs_ShouldReturnBadRequest_WhenBodyIsInvalid(
        string body)
    {
        using var client = _factory.CreateClient();

        using var content = new StringContent(
            body,
            Encoding.UTF8,
            "application/json");

        using var response = await client.PostAsync(
            ConfigUrl,
            content);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    private static object CreateRequest(
        params (Guid PluginId, string? Version)[] nodes)
    {
        return new
        {
            configVersionList = nodes.Select(node => new
            {
                pluginId = node.PluginId,
                version = node.Version
            }).ToArray()
        };
    }

    private static JsonElement AssertConfig(
        JsonElement config,
        Guid expectedNodeId,
        string expectedVersion)
    {
        Assert.Equal(
            expectedNodeId,
            config.GetProperty("pluginId").GetGuid());

        Assert.Equal(
            expectedVersion,
            config.GetProperty("version").GetString());

        var executionConfig =
            config.GetProperty("pluginExeJson");

        Assert.Equal(
            JsonValueKind.Object,
            executionConfig.ValueKind);

        return executionConfig;
    }


    private static void AssertSourceNodeConfig(
        JsonElement config)
    {
        Assert.True(
            config.TryGetProperty("$type", out var type),
            $"Missing '$type' in configuration: {config.GetRawText()}");

        Assert.Equal(
            "MicroService.DIP.ScenarioDesignerContract.DataContracts.PluginCommand, ETLEngineContract",
            type.GetString());

        Assert.Equal(
            "اجرای کد دستوری SQL",
            config.GetProperty("PluginTitle").GetString());

        Assert.Equal(
            "اجرای کد دستوری SQL",
            config.GetProperty("PluginLabel").GetString());

        Assert.Equal(
            Guid.Parse("20e64905-49e1-11f0-b432-08002744de90"),
            config.GetProperty("PluginId").GetGuid());

        var content = config.GetProperty("Content");

        Assert.Equal(JsonValueKind.Object, content.ValueKind);

        var variable = content.GetProperty("variable");

        Assert.Equal(JsonValueKind.String, variable.ValueKind);

        Assert.Equal("4", variable.GetString());
    }

    [Fact]
    public async Task GetConfigs_ShouldReturnAvailableVersion_WhenVersionIsOmitted()
    {
        using var client = _factory.CreateClient();

        var request = new
        {
            configVersionList = new[]
            {
                new
                {
                    pluginId = SourceNodeId
                }
            }
        };

        using var response = await client.PostAsJsonAsync(
            ConfigUrl,
            request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        var config = Assert.Single(
            document.RootElement
                .GetProperty("exeConfigList")
                .EnumerateArray());

        var executionConfig =
            AssertConfig(config, SourceNodeId, "10");

        AssertSourceNodeConfig(executionConfig);
    }
    [Fact]
    public async Task GetConfigs_ShouldReturnUnsupportedMediaType_WhenContentTypeIsInvalid()
    {
        using var client = _factory.CreateClient();

        using var content = new StringContent(
            "<request />",
            Encoding.UTF8,
            "application/xml");

        using var response = await client.PostAsync(
            ConfigUrl,
            content);

        Assert.Equal(
            HttpStatusCode.UnsupportedMediaType,
            response.StatusCode);
    }

    [Theory]
[InlineData(true, "Node not found.")]
[InlineData(false, "Node configuration version not found.")]
public async Task GetConfigs_ShouldRejectEntireBatch_WhenOneNodeIsInvalid/*  */(
    bool useUnknownNode,
    string expectedMessage)
{
    // Arrange
    using var client = _factory.CreateClient();

    var invalidNode = useUnknownNode
        ? (
            PluginId: Guid.Parse(
                "90000000-0000-4000-8000-000000000001"),
            Version: (string?)null
        )
        : (
            PluginId: DestinationNodeId,
            Version: (string?)"999"
        );

    var request = CreateRequest(
        (SourceNodeId, null),
        invalidNode);

    // Act
    using var response = await client.PostAsJsonAsync(
        ConfigUrl,
        request);

    // Assert
    Assert.Equal(
        HttpStatusCode.NotFound,
        response.StatusCode);

    using var document = JsonDocument.Parse(
        await response.Content.ReadAsStringAsync());

    var root = document.RootElement;

    Assert.Equal(
        expectedMessage,
        root.GetProperty("message").GetString());

    Assert.False(
        root.TryGetProperty("exeConfigList", out _));
}
}
