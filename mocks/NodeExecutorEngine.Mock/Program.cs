using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NodeExecutorEngine.Mock.Configuration;
using NodeExecutorEngine.Mock.Endpoints;
using NodeExecutorEngine.Mock.Messaging;
using NodeExecutorEngine.Mock.Observability;
using NodeExecutorEngine.Mock.Simulation;
using Wolverine;

namespace NodeExecutorEngine.Mock;

public static class Program
{
    public static void Main(string[] args)
    {
        var workerBuilder = Host.CreateApplicationBuilder(
            new HostApplicationBuilderSettings
            {
                Args = args,
                ContentRootPath = AppContext.BaseDirectory
            });

        string? controlPort =
            workerBuilder.Configuration[
                "MockExecutor:ControlPort"];

        if (string.IsNullOrWhiteSpace(controlPort))
        {
            ConfigureServices(
                workerBuilder.Services,
                workerBuilder.Configuration);

            using var host = workerBuilder.Build();

            InitializeServices(host.Services);

            host.Run();

            return;
        }

        if (!int.TryParse(
                controlPort,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out int port) ||
            port is < 1 or > 65535)
        {
            throw new InvalidOperationException(
                "Invalid MockExecutor:ControlPort.");
        }

        var webBuilder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                Args = args,
                ContentRootPath = AppContext.BaseDirectory
            });

        webBuilder.WebHost.ConfigureKestrel(options =>
        {
            options.Listen(IPAddress.Loopback, port);
        });

        ConfigureServices(
            webBuilder.Services,
            webBuilder.Configuration);

        var app = webBuilder.Build();

        InitializeServices(app.Services);

        TestControlEndpoints.Map(app);

        app.Run();
    }

    private static void ConfigureServices(
        IServiceCollection services,
        IConfiguration configuration)
    {
        var kafkaSettings =
            KafkaSettings.FromConfiguration(configuration);

        services.AddSingleton<ExecutorSimulator>();

        services.AddSingleton<ExecutionJournal>();

        services.AddWolverine(
            ExtensionDiscovery.ManualOnly,
            options =>
            {
                KafkaMessaging.Configure(
                    options,
                    kafkaSettings,
                    configuration);
            });
    }

    private static void InitializeServices(
        IServiceProvider services)
    {
        _ = services.GetRequiredService<ExecutorSimulator>();

        _ = services.GetRequiredService<ExecutionJournal>();
    }
}
