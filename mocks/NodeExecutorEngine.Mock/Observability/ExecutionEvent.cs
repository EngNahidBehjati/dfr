using System.Text.Json;

namespace NodeExecutorEngine.Mock.Observability;

public enum ExecutionEventType
{
    InitializeRequested,
    ExecuteRequested,
    CancelRequested,
    DisposeRequested,
    ChangeProcessorRequested,

    ReportPublishStarted,
    ReportPublished,
    ReportPublishFailed
}

public sealed record ExecutionEvent(
    long Sequence,
    Guid ExecutionId,
    Guid? NodeId,
    ExecutionEventType Type,
    JsonElement? Payload);
