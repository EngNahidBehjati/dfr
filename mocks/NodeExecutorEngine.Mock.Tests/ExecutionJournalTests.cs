using NodeExecutorEngine.Mock.Observability;
using Xunit;

namespace NodeExecutorEngine.Mock.Tests;

public sealed class ExecutionJournalTests
{
    [Fact]
    public void Record_ShouldPreserveDuplicateCommands()
    {
        var journal = new ExecutionJournal();

        Guid executionId = Guid.NewGuid();
        Guid nodeId = Guid.NewGuid();

        journal.Record(
            executionId,
            nodeId,
            ExecutionEventType.ExecuteRequested);

        journal.Record(
            executionId,
            nodeId,
            ExecutionEventType.ExecuteRequested);

        var events = journal.GetEvents(executionId);

        Assert.Equal(2, events.Count);

        Assert.Equal(1L, events[0].Sequence);
        Assert.Equal(2L, events[1].Sequence);

        Assert.All(
            events,
            item => Assert.Equal(nodeId, item.NodeId));
    }

    [Fact]
    public void GetEvents_ShouldKeepExecutionsIsolated()
    {
        var journal = new ExecutionJournal();

        Guid firstExecution = Guid.NewGuid();
        Guid secondExecution = Guid.NewGuid();

        journal.Record(
            firstExecution,
            Guid.NewGuid(),
            ExecutionEventType.ExecuteRequested);

        journal.Record(
            secondExecution,
            Guid.NewGuid(),
            ExecutionEventType.ExecuteRequested);

        var first = Assert.Single(
            journal.GetEvents(firstExecution));

        var second = Assert.Single(
            journal.GetEvents(secondExecution));

        Assert.Equal(firstExecution, first.ExecutionId);

        Assert.Equal(secondExecution, second.ExecutionId);
    }

    [Fact]
    public void GetEvents_ShouldReturnIndependentSnapshot()
    {
        var journal = new ExecutionJournal();

        Guid executionId = Guid.NewGuid();

        journal.Record(
            executionId,
            Guid.NewGuid(),
            ExecutionEventType.ExecuteRequested);

        var snapshot = journal.GetEvents(executionId);

        journal.Record(
            executionId,
            Guid.NewGuid(),
            ExecutionEventType.ExecuteRequested);

        Assert.Single(snapshot);

        Assert.Equal(
            2,
            journal.GetEvents(executionId).Count);
    }

    [Fact]
    public void Record_ShouldPreserveAllConcurrentEvents()
    {
        var journal = new ExecutionJournal();

        Guid executionId = Guid.NewGuid();

        const int eventCount = 1000;

        Parallel.For(0, eventCount, _ =>
        {
            journal.Record(
                executionId,
                Guid.NewGuid(),
                ExecutionEventType.ExecuteRequested);
        });

        var events = journal.GetEvents(executionId);

        Assert.Equal(eventCount, events.Count);

        var expectedSequences = Enumerable
            .Range(1, eventCount)
            .Select(number => (long)number)
            .ToArray();

        var actualSequences = events
            .Select(item => item.Sequence)
            .ToArray();

        Assert.Equal(
            expectedSequences,
            actualSequences);
    }

    [Fact]
    public void Record_ShouldPreservePayload()
    {
        var journal = new ExecutionJournal();

        Guid executionId = Guid.NewGuid();

        journal.Record(
            executionId,
            Guid.NewGuid(),
            ExecutionEventType.ExecuteRequested,
            new
            {
                Config = "{\"operation\":\"LoadOrders\"}"
            });

        var executionEvent = Assert.Single(
            journal.GetEvents(executionId));

        Assert.True(executionEvent.Payload.HasValue);

        Assert.Equal(
            "{\"operation\":\"LoadOrders\"}",
            executionEvent.Payload.Value
                .GetProperty("config")
                .GetString());
    }

    [Fact]
    public void Record_ShouldNotStoreEvents_WhenDisabled()
    {
        var journal = new ExecutionJournal(enabled: false);

        Guid executionId = Guid.NewGuid();

        journal.Record(
            executionId,
            Guid.NewGuid(),
            ExecutionEventType.ExecuteRequested);

        Assert.Empty(journal.GetEvents(executionId));
    }
}
