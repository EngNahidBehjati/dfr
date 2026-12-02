using NodeExecutorEngine.Mock.Contracts;
using NodeExecutorEngine.Mock.Handlers;
using Xunit;

namespace NodeExecutorEngine.Mock.Tests;

public sealed class InitializeDataFlowExecutionHandlerTests
{
    private static readonly Guid GraphExecutionId =
        new("10000000-0000-4000-8000-000000000001");

    private static readonly Guid UserId =
        new("20000000-0000-4000-8000-000000000001");

    private static readonly Guid DataFlowId =
        new("30000000-0000-4000-8000-000000000001");

    [Theory]
    [InlineData(
        "PROCESSOR_LIST",
        "50000000-0000-4000-8000-000000000001")]
    [InlineData(
        "SYSTEM_DEFAULT_PROCESSOR",
        null)]
    public void Handle_ShouldReturnSuccessfulReport(
        string processorType,
        string? processorId)
    {
        // Arrange
        var command = CreateCommand(
            GraphExecutionId,
            processorType,
            processorId is null
                ? null
                : Guid.Parse(processorId));

        // Act
        var report =
            InitializeDataFlowExecutionHandler
                .Handle(command);

        // Assert
        Assert.Equal(
            command.GraphExecutionId,
            report.GraphExecutionId);

        Assert.True(report.IsSucceeded);

        Assert.Null(report.Error);
    }

    [Fact]
    public void Handle_ShouldReturnSameResult_WhenCommandIsRepeated()
    {
        // Arrange
        var command = CreateCommand(
            GraphExecutionId,
            "SYSTEM_DEFAULT_PROCESSOR",
            null);

        // Act
        var firstReport =
            InitializeDataFlowExecutionHandler
                .Handle(command);

        var secondReport =
            InitializeDataFlowExecutionHandler
                .Handle(command);

        // Assert
        Assert.Equal(firstReport, secondReport);
    }

    [Fact]
    public void Handle_ShouldKeepGraphExecutionsIndependent()
    {
        // Arrange
        var firstCommand = CreateCommand(
            GraphExecutionId,
            "SYSTEM_DEFAULT_PROCESSOR",
            null);

        var secondCommand = CreateCommand(
            Guid.Parse(
                "10000000-0000-4000-8000-000000000002"),
            "SYSTEM_DEFAULT_PROCESSOR",
            null);

        // Act
        var firstReport =
            InitializeDataFlowExecutionHandler
                .Handle(firstCommand);

        var secondReport =
            InitializeDataFlowExecutionHandler
                .Handle(secondCommand);

        // Assert
        Assert.Equal(
            firstCommand.GraphExecutionId,
            firstReport.GraphExecutionId);

        Assert.Equal(
            secondCommand.GraphExecutionId,
            secondReport.GraphExecutionId);

        Assert.NotEqual(
            firstReport.GraphExecutionId,
            secondReport.GraphExecutionId);

        Assert.True(firstReport.IsSucceeded);
        Assert.True(secondReport.IsSucceeded);
    }

    [Fact]
    public void Handle_ShouldRejectNullCommand()
    {
        var exception =
            Assert.Throws<ArgumentNullException>(
                () => InitializeDataFlowExecutionHandler
                    .Handle(null!));

        Assert.Equal("command", exception.ParamName);
    }

    private static InitializeDataFlowExecutionCommand CreateCommand(
        Guid graphExecutionId,
        string processorType,
        Guid? processorId)
    {
        return new InitializeDataFlowExecutionCommand
        {
            GraphExecutionId = graphExecutionId,
            UserId = UserId,
            DataFlowId = DataFlowId,

            ProcessorInfo = new ProcessorInfo
            {
                ProcessorType = processorType,
                ProcessorId = processorId
            }
        };
    }
}
