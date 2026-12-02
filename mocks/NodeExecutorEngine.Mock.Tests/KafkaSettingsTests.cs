using Microsoft.Extensions.Configuration;
using NodeExecutorEngine.Mock.Configuration;
using Xunit;

namespace NodeExecutorEngine.Mock.Tests;

public sealed class KafkaSettingsTests
{
    [Fact]
    public void FromConfiguration_ShouldLoadSettings()
    {
        // Arrange
        var configuration = CreateConfiguration(
            "127.0.0.1:9092",
            "test-",
            "executor-tests");

        // Act
        var settings =
            KafkaSettings.FromConfiguration(configuration);

        // Assert
        Assert.Equal(
            "127.0.0.1:9092",
            settings.BootstrapServer);

        Assert.Equal(
            "test-",
            settings.TopicPrefix);

        Assert.Equal(
            "executor-tests",
            settings.ConsumerGroupId);

        Assert.Equal(
            "test-dataflow-command",
            settings.CommandTopic);

        Assert.Equal(
            "test-dataflow-report",
            settings.ReportTopic);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FromConfiguration_ShouldUseUnprefixedTopics_WhenPrefixIsAbsent(
        string? prefix)
    {
        var configuration = CreateConfiguration(
            "127.0.0.1:9092",
            prefix,
            "executor-tests");

        var settings =
            KafkaSettings.FromConfiguration(configuration);

        Assert.Equal(
            string.Empty,
            settings.TopicPrefix);

        Assert.Equal(
            "dataflow-command",
            settings.CommandTopic);

        Assert.Equal(
            "dataflow-report",
            settings.ReportTopic);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FromConfiguration_ShouldRejectInvalidBootstrapServer(
        string? bootstrapServer)
    {
        var configuration = CreateConfiguration(
            bootstrapServer,
            "test-",
            "executor-tests");

        var exception =
            Assert.Throws<InvalidOperationException>(
                () => KafkaSettings.FromConfiguration(
                    configuration));

        Assert.Equal(
            "AppSettings:Kafka:BootstrapServer is required.",
            exception.Message);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FromConfiguration_ShouldRejectInvalidConsumerGroup(
        string? consumerGroupId)
    {
        var configuration = CreateConfiguration(
            "127.0.0.1:9092",
            "test-",
            consumerGroupId);

        var exception =
            Assert.Throws<InvalidOperationException>(
                () => KafkaSettings.FromConfiguration(
                    configuration));

        Assert.Equal(
            "AppSettings:Kafka:ConsumerGroupId is required.",
            exception.Message);
    }

    [Fact]
    public void FromConfiguration_ShouldRejectNullConfiguration()
    {
        Assert.Throws<ArgumentNullException>(
            () => KafkaSettings.FromConfiguration(null!));
    }

    private static IConfiguration CreateConfiguration(
        string? bootstrapServer,
        string? prefix,
        string? consumerGroupId)
    {
        var values = new Dictionary<string, string?>
        {
            ["AppSettings:Kafka:BootstrapServer"] =
                bootstrapServer,

            ["AppSettings:Kafka:TopicPrefix"] =
                prefix,

            ["AppSettings:Kafka:ConsumerGroupId"] =
                consumerGroupId
        };

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }
}
