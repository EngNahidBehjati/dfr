using System.Text;
using System.Text.Json;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

public sealed class ExecutionJournalReaderTests
{
    [Fact]
    public async Task Read_ShouldPreserveDuplicateCommands()
    {
        string path = Path.GetTempFileName();

        try
        {
            await File.WriteAllTextAsync(
                path,
                CreateEvent(1) + "\n" +
                CreateEvent(2) + "\n");

            var reader = new ExecutionJournalReader(path);

            var events = await reader.ReadAsync();

            Assert.Equal(2, events.Count);

            Assert.Equal(1L, events[0].Sequence);
            Assert.Equal(2L, events[1].Sequence);

            Assert.Equal(
                events[0].NodeId,
                events[1].NodeId);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Read_ShouldIgnoreOnlyUnfinishedTrailingLine()
    {
        string path = Path.GetTempFileName();

        try
        {
            using var writer = new FileStream(
                path,
                FileMode.Create,
                FileAccess.Write,
                FileShare.Read);

            string secondEvent = CreateEvent(2);

            int splitIndex = secondEvent.Length / 2;

            byte[] initialContent = Encoding.UTF8.GetBytes(
                CreateEvent(1) + "\n" +
                secondEvent[..splitIndex]);

            await writer.WriteAsync(
                initialContent.AsMemory());

            await writer.FlushAsync();

            var reader = new ExecutionJournalReader(path);

            var firstSnapshot = await reader.ReadAsync();

            Assert.Single(firstSnapshot);

            byte[] remainingContent =
                Encoding.UTF8.GetBytes(
                    secondEvent[splitIndex..] + "\n");

            await writer.WriteAsync(
                remainingContent.AsMemory());

            await writer.FlushAsync();

            var secondSnapshot = await reader.ReadAsync();

            Assert.Equal(2, secondSnapshot.Count);

            Assert.Equal(
                2L,
                secondSnapshot[1].Sequence);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Read_ShouldRejectMalformedCompleteLine()
    {
        string path = Path.GetTempFileName();

        try
        {
            await File.WriteAllTextAsync(
                path,
                CreateEvent(1) + "\n" +
                "{invalid-json}\n");

            var reader = new ExecutionJournalReader(path);

            await Assert.ThrowsAsync<InvalidDataException>(
                () => reader.ReadAsync());
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static string CreateEvent(long sequence)
    {
        return JsonSerializer.Serialize(new
        {
            sequence,

            eventType = "CommandReceived",

            graphExecutionId = Guid.Parse(
                "e2e00000-0000-4000-8000-000000000001"),

            nodeId = Guid.Parse(
                "e2e00000-0000-4000-8000-000000000011"),

            messageType = "ExecuteNodeCommand",

            payload = new
            {
                config = "{}"
            }
        });
    }
}
