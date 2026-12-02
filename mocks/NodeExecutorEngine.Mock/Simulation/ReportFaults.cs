using NodeExecutorEngine.Mock.Contracts;

namespace NodeExecutorEngine.Mock.Simulation;

internal static class ReportFaults
{
    private static readonly Guid WrongGraphId =
        Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff1");

    private static readonly Guid WrongNodeId =
        Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff2");

    private static readonly Guid WrongPortId =
        Guid.Parse("ffffffff-ffff-4fff-8fff-fffffffffff3");

    internal static Guid GraphId(
        Guid id,
        SimulationRule rule)
    {
        return rule.Delivery == Delivery.WrongGraphId
            ? WrongGraphId
            : id;
    }

    internal static Guid NodeId(
        Guid id,
        SimulationRule rule)
    {
        return rule.Delivery == Delivery.WrongNodeId
            ? WrongNodeId
            : id;
    }

    internal static Guid PortId(
        Guid id,
        SimulationRule rule)
    {
        return rule.Delivery == Delivery.WrongPortId
            ? WrongPortId
            : id;
    }

    internal static GraphExecutionError? Error(
        GraphExecutionError? error,
        SimulationRule rule)
    {
        return rule.Delivery == Delivery.MissingError
            ? null
            : error;
    }
}
