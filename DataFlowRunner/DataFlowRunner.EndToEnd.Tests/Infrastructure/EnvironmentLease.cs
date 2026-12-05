using System.Net;
using System.Net.Sockets;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal static class EnvironmentLease
{
    public static FileStream Acquire(TestSettings settings)
    {
        string directory = Path.Combine(
            Path.GetTempPath(),
            "dfr-e2e");

        Directory.CreateDirectory(directory);

        string lockPath = Path.Combine(
            directory,
            "environment.lock");

        FileStream lease;

        try
        {
            lease = new FileStream(
                lockPath,
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None);
        }
        catch (IOException exception)
        {
            throw new InvalidOperationException(
                "Could not acquire the E2E environment lock. " +
                "Another environment may already be running. " +
                $"Lock path: {lockPath}",
                exception);
        }

        try
        {
            EnsurePortAvailable(
                settings.RunnerBaseAddress.Port);

            EnsurePortAvailable(
                settings.BuilderBaseAddress.Port);

            EnsurePortAvailable(
                settings.ExecutorControlBaseAddress.Port);

            return lease;
        }
        catch
        {
            lease.Dispose();

            throw;
        }
    }

    private static void EnsurePortAvailable(int port)
    {
        var listener = new TcpListener(
            IPAddress.Loopback,
            port);

        try
        {
            listener.Start();
        }
        catch (SocketException exception)
        {
            throw new InvalidOperationException(
                $"Required E2E port {port} is unavailable.",
                exception);
        }
        finally
        {
            listener.Stop();
        }
    }
}
