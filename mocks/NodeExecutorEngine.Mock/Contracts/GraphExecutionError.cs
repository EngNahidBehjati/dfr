namespace NodeExecutorEngine.Mock.Contracts;

public sealed record GraphExecutionError(
    string ErrorMessage,
    string StackTrace);
