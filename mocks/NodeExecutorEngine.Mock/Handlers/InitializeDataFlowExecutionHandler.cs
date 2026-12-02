using NodeExecutorEngine.Mock.Contracts;

namespace NodeExecutorEngine.Mock.Handlers;

public sealed class InitializeDataFlowExecutionHandler
{
    public static DataFlowExecutionInitializedReport Handle(
        InitializeDataFlowExecutionCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);

        return new DataFlowExecutionInitializedReport
        {
            GraphExecutionId = command.GraphExecutionId,
            IsSucceeded = true,
            Error = null
        };
    }
}
