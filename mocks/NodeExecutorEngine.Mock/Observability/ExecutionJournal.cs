using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace NodeExecutorEngine.Mock.Observability;

public sealed class ExecutionJournal : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly object _gate = new();

    private readonly StreamWriter? _writer;

    private long _sequence;

    public ExecutionJournal(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var path = configuration["MockExecutor:JournalPath"];

        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        var fullPath = Path.GetFullPath(path);

        Directory.CreateDirectory(
            Path.GetDirectoryName(fullPath)!);

        var stream = new FileStream(
            fullPath,
            FileMode.CreateNew,
            FileAccess.Write,
            FileShare.Read);

        _writer = new StreamWriter(stream)
        {
            AutoFlush = true
        };
    }

    internal void Record(
        string eventType,
        Guid graphExecutionId,
        Guid? nodeId,
        object message)
    {
        if (_writer is null)
        {
            return;
        }

        lock (_gate)
        {
            var sequence = _sequence + 1;

            var entry = new
            {
                Sequence = sequence,
                EventType = eventType,
                GraphExecutionId = graphExecutionId,
                NodeId = nodeId,
                MessageType = message.GetType().Name,
                Payload = message
            };

            var json = JsonSerializer.Serialize(
                entry,
                JsonOptions);

            _writer.WriteLine(json);

            _sequence = sequence;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
        }
    }
}
