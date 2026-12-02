using NodeExecutorEngine.Mock.Contracts;

namespace NodeExecutorEngine.Mock.Handlers;

// Preserve the original pure method for existing tests; this type is not discovered by Wolverine.
public sealed class InitializeDataFlowExecutionHandler
{
    public static DataFlowExecutionInitializedReport Handle(InitializeDataFlowExecutionCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        return CreateSuccess(command.GraphExecutionId);
    }

    internal static DataFlowExecutionInitializedReport CreateSuccess(Guid graphId) => new()
    {
        GraphExecutionId = graphId,
        IsSucceeded = true,
        Error = null
    };
}
