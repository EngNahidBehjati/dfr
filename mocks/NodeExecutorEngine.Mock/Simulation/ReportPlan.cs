using NodeExecutorEngine.Mock.Contracts;

namespace NodeExecutorEngine.Mock.Simulation;

public enum ReportKind { Initialized, Succeeded, Failed, Canceled, NotInitialized }

// A local scheduled message, never a Runner/Executor wire contract.
public sealed record ReportPlan(
    ReportKind Kind,
    Guid GraphId,
    Guid NodeId,
    bool IsSucceeded,
    GraphExecutionError? Error,
    SimulationRule Rule,
    Guid AttemptId = default);

internal static class SimulatedErrors
{
    internal static GraphExecutionError For(Outcome outcome, SimulationRule rule) => new(
        rule.ErrorMessage ?? (outcome switch
        {
            Outcome.Unauthorized => "Simulated executor access denied.",
            Outcome.ProcessorUnavailable => "Simulated processor unavailable or inaccessible.",
            Outcome.InvalidConfiguration => "Simulated invalid node configuration.",
            Outcome.InvalidDynamicParameters => "Simulated invalid dynamic parameters.",
            _ => "Simulated executor operation failed."
        }),
        rule.StackTrace ?? "Simulated executor stack trace.");
}
