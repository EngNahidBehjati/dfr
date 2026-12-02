using NodeExecutorEngine.Mock.Contracts;

namespace NodeExecutorEngine.Mock.Handlers;

public sealed class InitializeDataFlowExecutionHandler
{
    public static DataFlowExecutionInitializedReport Handle(
        InitializeDataFlowExecutionCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return CreateSuccess(command.GraphExecutionId);
    }

    internal static DataFlowExecutionInitializedReport CreateSuccess(
        Guid graphId)
    {
        return new DataFlowExecutionInitializedReport
        {
            GraphExecutionId = graphId,
            IsSucceeded = true,
            Error = null
        };
    }
}
