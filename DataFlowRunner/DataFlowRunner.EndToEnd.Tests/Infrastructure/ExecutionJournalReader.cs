using System.Text.Json;
using DataFlowRunner.EndToEnd.Tests.Contracts;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal sealed class ExecutionJournalReader
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private const int MaxSnapshotBytes = 32 * 1024 * 1024;

    private readonly string _journalPath;

    public ExecutionJournalReader(string journalPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(
            journalPath);

        _journalPath = Path.GetFullPath(journalPath);
    }

    public async Task<IReadOnlyList<ExecutionEvent>> ReadAsync(
        CancellationToken cancellationToken = default)
    {
        using var stream = new FileStream(
            _journalPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite,
            bufferSize: 4096,
            options: FileOptions.Asynchronous |
                     FileOptions.SequentialScan);

        long snapshotLength = stream.Length;

        if (snapshotLength > MaxSnapshotBytes)
        {
            throw new InvalidDataException(
                $"Journal exceeds the maximum snapshot size. " +
                $"Path: {_journalPath}. " +
                $"Size: {snapshotLength} bytes.");
        }

        var buffer = new byte[(int)snapshotLength];

        await stream.ReadExactlyAsync(
            buffer.AsMemory(),
            cancellationToken);

        return ParseSnapshot(
            buffer,
            cancellationToken);
    }

    private IReadOnlyList<ExecutionEvent> ParseSnapshot(
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        var events = new List<ExecutionEvent>();

        int offset = 0;
        int lineNumber = 0;

        long expectedSequence = 1;

        while (offset < buffer.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int lineEnd = Array.IndexOf(
                buffer,
                (byte)'\n',
                offset);

            if (lineEnd < 0)
            {
                // Ignore only the unfinished trailing line.
                break;
            }

            lineNumber++;

            ExecutionEvent executionEvent;

            try
            {
                executionEvent =
                    JsonSerializer.Deserialize<ExecutionEvent>(
                        buffer.AsSpan(
                            offset,
                            lineEnd - offset),
                        JsonOptions)

                    ?? throw new JsonException(
                        "Journal event cannot be null.");
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(
                    $"Invalid JSON at journal line {lineNumber}. " +
                    $"Path: {_journalPath}",
                    exception);
            }

            if (executionEvent.Sequence != expectedSequence)
            {
                throw new InvalidDataException(
                    $"Unexpected journal sequence at line " +
                    $"{lineNumber}. " +
                    $"Expected {expectedSequence}, " +
                    $"received {executionEvent.Sequence}.");
            }

            if (string.IsNullOrWhiteSpace(
                    executionEvent.EventType) ||

                string.IsNullOrWhiteSpace(
                    executionEvent.MessageType) ||

                executionEvent.Payload.ValueKind !=
                    JsonValueKind.Object)
            {
                throw new InvalidDataException(
                    $"Invalid execution event at journal " +
                    $"line {lineNumber}.");
            }

            events.Add(executionEvent);

            expectedSequence++;

            offset = lineEnd + 1;
        }

        return events;
    }
}
