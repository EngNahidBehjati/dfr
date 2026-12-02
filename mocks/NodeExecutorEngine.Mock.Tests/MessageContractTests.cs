using System.Text.Json;
using NodeExecutorEngine.Mock.Contracts;
using Wolverine.Attributes;
using Xunit;

namespace NodeExecutorEngine.Mock.Tests;

public sealed class MessageContractTests
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    [Theory]
    [InlineData(
        typeof(InitializeDataFlowExecutionCommand),
        "InitializeDataFlowExecutionCommand")]
    [InlineData(
        typeof(DataFlowExecutionInitializedReport),
        "DataFlowExecutionInitializedReport")]
    public void Message_ShouldHaveExpectedIdentity(
        Type messageType,
        string expectedIdentity)
    {
        var attribute = Assert.Single(
            messageType.GetCustomAttributesData(),
            attribute => attribute.AttributeType ==
                        typeof(MessageIdentityAttribute));

        var argument = Assert.Single(
            attribute.ConstructorArguments);

        Assert.Equal(
            expectedIdentity,
            Assert.IsType<string>(argument.Value));
    }

    [Fact]
    public void InitializationCommand_ShouldDeserializeAllFields()
    {
        const string json =
            """
            {
              "graphExecutionId":
                "10000000-0000-4000-8000-000000000001",

              "userId":
                "20000000-0000-4000-8000-000000000001",

              "dataFlowId":
                "30000000-0000-4000-8000-000000000001",

              "processorInfo": {
                "processorType": "PROCESSOR_LIST",

                "processorId":
                  "50000000-0000-4000-8000-000000000001"
              }
            }
            """;

        var command =
            JsonSerializer.Deserialize
                <InitializeDataFlowExecutionCommand>(
                    json,
                    JsonOptions);

        Assert.NotNull(command);

        Assert.Equal(
            Guid.Parse(
                "10000000-0000-4000-8000-000000000001"),
            command.GraphExecutionId);

        Assert.Equal(
            Guid.Parse(
                "20000000-0000-4000-8000-000000000001"),
            command.UserId);

        Assert.Equal(
            Guid.Parse(
                "30000000-0000-4000-8000-000000000001"),
            command.DataFlowId);

        Assert.Equal(
            "PROCESSOR_LIST",
            command.ProcessorInfo.ProcessorType);

        Assert.Equal(
            Guid.Parse(
                "50000000-0000-4000-8000-000000000001"),
            command.ProcessorInfo.ProcessorId);
    }

    [Fact]
    public void InitializationCommand_ShouldSupportNullProcessorId()
    {
        const string json =
            """
            {
              "graphExecutionId":
                "10000000-0000-4000-8000-000000000001",

              "userId":
                "20000000-0000-4000-8000-000000000001",

              "dataFlowId":
                "30000000-0000-4000-8000-000000000001",

              "processorInfo": {
                "processorType": "SYSTEM_DEFAULT_PROCESSOR",
                "processorId": null
              }
            }
            """;

        var command =
            JsonSerializer.Deserialize
                <InitializeDataFlowExecutionCommand>(
                    json,
                    JsonOptions);

        Assert.NotNull(command);

        Assert.Equal(
            "SYSTEM_DEFAULT_PROCESSOR",
            command.ProcessorInfo.ProcessorType);

        Assert.Null(command.ProcessorInfo.ProcessorId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void InitializationReport_ShouldSerializeExpectedFields(
        bool isSucceeded)
    {
        var graphExecutionId = Guid.NewGuid();

        var report =
            new DataFlowExecutionInitializedReport
            {
                GraphExecutionId = graphExecutionId,

                IsSucceeded = isSucceeded,

                Error = isSucceeded
                    ? null
                    : new GraphExecutionError(
                        "Initialization failed.",
                        "Mock stack trace")
            };

        var json =
            JsonSerializer.SerializeToElement(
                report,
                JsonOptions);

        Assert.Equal(
            graphExecutionId,
            json.GetProperty("graphExecutionId").GetGuid());

        Assert.Equal(
            isSucceeded,
            json.GetProperty("isSucceeded").GetBoolean());

        var error = json.GetProperty("error");

        if (isSucceeded)
        {
            Assert.Equal(
                JsonValueKind.Null,
                error.ValueKind);
        }
        else
        {
            Assert.Equal(
                JsonValueKind.Object,
                error.ValueKind);

            Assert.Equal(
                "Initialization failed.",
                error.GetProperty("errorMessage").GetString());

            Assert.Equal(
                "Mock stack trace",
                error.GetProperty("stackTrace").GetString());
        }
    }
}
