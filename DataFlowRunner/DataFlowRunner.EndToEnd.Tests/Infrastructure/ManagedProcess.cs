using System.Diagnostics;

namespace DataFlowRunner.EndToEnd.Tests.Infrastructure;

internal sealed class ManagedProcess : IAsyncDisposable
{
    private readonly Process _process;

    private readonly Task _outputPump;

    private readonly Task _errorPump;

    private readonly TimeSpan _shutdownTimeout;

    private bool _disposed;

    public string Name { get; }

    public string OutputLogPath { get; }

    public string ErrorLogPath { get; }

    private ManagedProcess(
        string name,
        Process process,
        string artifactDirectory,
        TimeSpan shutdownTimeout)
    {
        Name = name;

        _process = process;

        _shutdownTimeout = shutdownTimeout;

        OutputLogPath = Path.Combine(
            artifactDirectory,
            $"{name}.stdout.log");

        ErrorLogPath = Path.Combine(
            artifactDirectory,
            $"{name}.stderr.log");

        _outputPump = PumpOutputAsync(
            _process.StandardOutput,
            OutputLogPath);

        _errorPump = PumpOutputAsync(
            _process.StandardError,
            ErrorLogPath);
    }

    public static ManagedProcess Start(
        string name,
        string assemblyPath,
        IReadOnlyDictionary<string, string> environment,
        string artifactDirectory,
        TimeSpan shutdownTimeout)
    {
        assemblyPath = Path.GetFullPath(assemblyPath);

        if (!File.Exists(assemblyPath))
        {
            throw new FileNotFoundException(
                $"Executable assembly for {name} was not found.",
                assemblyPath);
        }

        Directory.CreateDirectory(artifactDirectory);

        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",

            WorkingDirectory =
                Path.GetDirectoryName(assemblyPath)!,

            UseShellExecute = false,

            RedirectStandardOutput = true,

            RedirectStandardError = true,

            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add(assemblyPath);

        foreach (var item in environment)
        {
            startInfo.Environment[item.Key] =
                item.Value;
        }

        var process = new Process
        {
            StartInfo = startInfo
        };

        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException(
                    $"Could not start {name}.");
            }
        }
        catch
        {
            process.Dispose();

            throw;
        }

        return new ManagedProcess(
            name,
            process,
            artifactDirectory,
            shutdownTimeout);
    }

    public void EnsureRunning()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(Name);
        }

        if (_process.HasExited)
        {
            throw new InvalidOperationException(
                $"{Name} exited unexpectedly. " +
                $"Exit code: {_process.ExitCode}. " +
                $"Output: {OutputLogPath}. " +
                $"Error: {ErrorLogPath}.");
        }

        if (_outputPump.IsFaulted)
        {
            _outputPump.GetAwaiter().GetResult();
        }

        if (_errorPump.IsFaulted)
        {
            _errorPump.GetAwaiter().GetResult();
        }
    }

    private static async Task PumpOutputAsync(
        StreamReader source,
        string destinationPath)
    {
        using var destination = new StreamWriter(
            destinationPath,
            append: false);

        destination.AutoFlush = true;

        while (true)
        {
            string? line = await source.ReadLineAsync();

            if (line is null)
            {
                return;
            }

            await destination.WriteLineAsync(line);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            if (!_process.HasExited)
            {
                try
                {
                    _process.Kill(
                        entireProcessTree: true);
                }
                catch (InvalidOperationException)
                    when (_process.HasExited)
                {
                    // Process exited before Kill.
                }
            }

            using var timeout =
                new CancellationTokenSource(
                    _shutdownTimeout);

            await _process.WaitForExitAsync(
                timeout.Token);

            await Task.WhenAll(
                    _outputPump,
                    _errorPump)
                .WaitAsync(timeout.Token);
        }
        finally
        {
            _process.Dispose();
        }
    }
}
