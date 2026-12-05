using System.Text.Json;

namespace NodeExecutorEngine.Mock.Observability;

public sealed class ExecutionJournal
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly object _gate = new();

    private readonly Dictionary<Guid, List<ExecutionEvent>>
        _eventsByExecution = new();

    private readonly bool _enabled;

    private long _sequence;

    public ExecutionJournal(bool enabled = true)
    {
        _enabled = enabled;
    }

    public void Record(
        Guid executionId,
        Guid? nodeId,
        ExecutionEventType type,
        object? payload = null)
    {
        if (!_enabled)
        {
            return;
        }

        JsonElement? serializedPayload = payload is null
            ? null
            : JsonSerializer.SerializeToElement(
                payload,
                JsonOptions);

        lock (_gate)
        {
            if (!_eventsByExecution.TryGetValue(
                    executionId,
                    out var events))
            {
                events = new List<ExecutionEvent>();

                _eventsByExecution.Add(
                    executionId,
                    events);
            }

            var executionEvent = new ExecutionEvent(
                Sequence: ++_sequence,
                ExecutionId: executionId,
                NodeId: nodeId,
                Type: type,
                Payload: serializedPayload);

            events.Add(executionEvent);
        }
    }

    public IReadOnlyList<ExecutionEvent> GetEvents(
        Guid executionId)
    {
        lock (_gate)
        {
            return _eventsByExecution.TryGetValue(
                executionId,
                out var events)
                ? events.ToArray()
                : Array.Empty<ExecutionEvent>();
        }
    }
}
