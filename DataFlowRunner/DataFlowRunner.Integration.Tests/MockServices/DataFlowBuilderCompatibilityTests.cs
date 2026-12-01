using System.Net;
using System.Text.Json;
using DataFlowRunner.Common.Authentication.Models;
using DataFlowRunner.DataFlowAuthorization.Abstractions;
using DataFlowRunner.DataFlowDynamicParameters.Abstractions.Infrastructure;
using DataFlowRunner.DataFlowDynamicParameters.Models;
using DataFlowRunner.DataFlowNodeConfigs.Abstractions;
using DataFlowRunner.DataFlowNodeConfigs.Models;
using DataFlowRunner.DataFlowSnapshot.Abstractions;
using DataFlowRunner.DataFlowSnapshot.Mappers;
using DataFlowRunner.DataFlowSnapshot.Models;
using DataFlowRunner.GraphCore.Abstractions;
using DataFlowRunner.GraphCore.Business;
using DataFlowRunner.Integration.Tests.Common.MockServices;
using DataFlowRunner.Language.LanguageDictionary;
using NSubstitute;
using Refit;
using Xunit;

namespace DataFlowRunner.Integration.Tests.MockServices;

public sealed class DataFlowBuilderCompatibilityTests
    : IClassFixture<MockBuilderFixture>
{
    private static readonly Guid PipelineId =
        new("10000000-0000-4000-8000-000000000001");

    private static readonly Guid SourceNodeId =
        new("20000000-0000-4000-8000-000000000001");

    private static readonly Guid DestinationNodeId =
        new("20000000-0000-4000-8000-000000000002");

    private static readonly Guid SourcePortId =
        new("30000000-0000-4000-8000-000000000001");

    private static readonly Guid DestinationPortId =
        new("30000000-0000-4000-8000-000000000002");

    private static readonly Guid EdgeId =
        new("40000000-0000-4000-8000-000000000001");

    private static readonly AuthenticationCookie Cookie =
        new("Auth-Token=mock-test-token");

    private readonly MockBuilderFixture _fixture;

    public DataFlowBuilderCompatibilityTests(
        MockBuilderFixture fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(1L)]
    public async Task GetTopology_ShouldDeserializeAndMapToGraph(
        long? version)
    {
        // Arrange
        using var httpClient = _fixture.CreateClient();

        var client =
            RestService.For<IDataFlowTopologyClientApi>(
                httpClient);

        // Act
        DataFlowTopologyDto response =
            await client.GetDataFlowTopologyAsync(
                PipelineId,
                Cookie,
                version);

        // Assert
        Assert.Equal(1L, response.DataFlowVersion);

        var nodes = response.Topology.Nodes
            .ToDictionary(node => node.NodeId);

        Assert.Equal(2, nodes.Count);

        Assert.Equal(10L, nodes[SourceNodeId].Version);
        Assert.Equal(20L, nodes[DestinationNodeId].Version);

        Assert.Equal("Default", nodes[SourceNodeId].NodeType);
        Assert.Equal("Default", nodes[DestinationNodeId].NodeType);

        var sourcePort =
            Assert.Single(nodes[SourceNodeId].Ports);

        var destinationPort =
            Assert.Single(nodes[DestinationNodeId].Ports);

        Assert.Equal(SourcePortId, sourcePort.Id);

        Assert.Equal(
            PortDirectionDto.Out,
            sourcePort.Type);

        Assert.Equal(DestinationPortId, destinationPort.Id);

        Assert.Equal(
            PortDirectionDto.In,
            destinationPort.Type);

        var edge = Assert.Single(response.Topology.Edges);

        Assert.Equal(EdgeId, edge.EdgeId);
        Assert.Equal(SourceNodeId, edge.FromNode);
        Assert.Equal(DestinationNodeId, edge.ToNode);
        Assert.Equal(SourcePortId, edge.FromPort);
        Assert.Equal(DestinationPortId, edge.ToPort);

        Assert.Equal(
            "PROCESSOR_LIST",
            response.Topology.ProcessorInfo.ProcessorType);

        Assert.Equal(
            Guid.Parse("50000000-0000-4000-8000-000000000001"),
            response.Topology.ProcessorInfo.ProcessorId);

        Assert.Equal(
            "PIPELINE_EXECUTOR",
            response.Topology.ExecutionSettings.ExecutorType);

        Assert.Null(
            response.Topology.ExecutionSettings.ExecutorId);

        var graphFactory = new GraphFactory(
            Substitute.For<ILanguageDictionaryProvider>());

        var mapper = new TopologyMapper(graphFactory);

        IGraph graph = mapper.MapToGraph(PipelineId, response);

        Assert.Equal(
            2,
            graph.GetAllNodes().Count);

        var graphNodeIds = graph.GetAllNodes()
            .Select(node => node.Id.Value)
            .ToHashSet();

        Assert.True(
            graphNodeIds.SetEquals(
                new[] { SourceNodeId, DestinationNodeId }));

        var graphEdge = Assert.Single(graph.GetAllEdges());

        Assert.Equal(EdgeId, graphEdge.Id.Value);

        Assert.Equal(
            SourceNodeId,
            graphEdge.FromNodeId.Value);

        Assert.Equal(
            DestinationNodeId,
            graphEdge.ToNodeId.Value);
    }

    [Fact]
    public async Task GetConfigurations_ShouldPreserveRawJson()
    {
        // Arrange
        using var httpClient = _fixture.CreateClient();

        var client =
            RestService.For<INodeConfigRetrieveClientApi>(
                httpClient);

        var request = new RequestDateFlowNodeConfigsDto(
        [
            new RequestNodeConfigDto(SourceNodeId, null),
            new RequestNodeConfigDto(DestinationNodeId, null)
        ]);

        // Act
        ResponseDataFlowNodeConfigsDto response =
            await client.RetrieveNodeConfigsAsync(
                PipelineId,
                Cookie,
                request);

        // Assert
        var configs = response.ResponseNodeConfigs
            .ToDictionary(config => config.NodeId);

        Assert.Equal(2, configs.Count);

        Assert.Equal("10", configs[SourceNodeId].Version);
        Assert.Equal("20", configs[DestinationNodeId].Version);

        using var sourceDocument = JsonDocument.Parse(
            configs[SourceNodeId].Config);

        var source = sourceDocument.RootElement;

        Assert.Equal(JsonValueKind.Object, source.ValueKind);

        Assert.Equal(
            "MicroService.DIP.ScenarioDesignerContract.DataContracts.PluginCommand, ETLEngineContract",
            source.GetProperty("$type").GetString());

        Assert.Equal(
            "اجرای کد دستوری SQL",
            source.GetProperty("PluginTitle").GetString());

        Assert.Equal(
            "اجرای کد دستوری SQL",
            source.GetProperty("PluginLabel").GetString());

        Assert.Equal(
            Guid.Parse("20e64905-49e1-11f0-b432-08002744de90"),
            source.GetProperty("PluginId").GetGuid());

        var variable = source
            .GetProperty("Content")
            .GetProperty("variable");

        Assert.Equal(JsonValueKind.String, variable.ValueKind);
        Assert.Equal("4", variable.GetString());

        using var destinationDocument = JsonDocument.Parse(
            configs[DestinationNodeId].Config);

        Assert.Equal(
            JsonValueKind.Object,
            destinationDocument.RootElement.ValueKind);

        Assert.Empty(
            destinationDocument.RootElement.EnumerateObject());
    }

    [Fact]
    public async Task GetDynamicParameters_ShouldDeserializeDefinitions()
    {
        // Arrange
        using var httpClient = _fixture.CreateClient();

        var client =
            RestService.For<IDataFlowDynamicParametersClientApi>(
                httpClient);

        var request = new RequestDataFlowDynamicParametersDto(
        [
            SourceNodeId,
            DestinationNodeId
        ]);

        // Act
        ResponseDataFlowDynamicParametersDto response =
            await client.GetDataFlowDynamicParametersAsync(
                PipelineId,
                Cookie,
                request);

        // Assert
        var node = Assert.Single(
            response.NodeDynamicParameters);

        Assert.Equal(DestinationNodeId, node.NodeId);

        var parameters = node.DynamicParameters
            .ToDictionary(parameter => parameter.Name);

        Assert.Equal(2, parameters.Count);

        var age = parameters["minimum_age"];

        Assert.Equal(
            "60000000-0000-4000-8000-000000000001",
            age.Id);

        Assert.Equal("INTEGER", age.DataType);
        Assert.True(age.Required);
        Assert.False(age.IsList);
        Assert.Null(age.DefaultValue);

        var countries = parameters["countries"];

        Assert.Equal(
            "60000000-0000-4000-8000-000000000002",
            countries.Id);

        Assert.Equal("TEXT", countries.DataType);
        Assert.False(countries.Required);
        Assert.True(countries.IsList);

        var defaultValue =
            JsonSerializer.SerializeToElement(
                countries.DefaultValue);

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
    public async Task CheckAuthorization_ShouldSucceed_ForKnownPipeline()
    {
        // Arrange
        using var httpClient = _fixture.CreateClient();

        var client =
            RestService.For<IDataFlowAuthorizationClientApi>(
                httpClient);

        // Act and Assert
        await client.CheckDataFlowAuthorizationAsync(
            PipelineId,
            Cookie);
    }

    [Fact]
    public async Task CheckAuthorization_ShouldFail_ForUnknownPipeline()
    {
        // Arrange
        using var httpClient = _fixture.CreateClient();

        var client =
            RestService.For<IDataFlowAuthorizationClientApi>(
                httpClient);

        // Act
        var exception =
            await Assert.ThrowsAnyAsync<ApiException>(
                () => client.CheckDataFlowAuthorizationAsync(
                    Guid.Empty,
                    Cookie));

        // Assert
        Assert.Equal(
            HttpStatusCode.NotFound,
            exception.StatusCode);
    }
}
