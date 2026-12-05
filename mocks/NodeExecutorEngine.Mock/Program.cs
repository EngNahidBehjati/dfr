using NodeExecutorEngine.Mock.Observability;
using Microsoft.Extensions.DependencyInjection;
using NodeExecutorEngine.Mock.Simulation;
using Microsoft.Extensions.Hosting;
using NodeExecutorEngine.Mock.Configuration;
using NodeExecutorEngine.Mock.Messaging;
using Wolverine;

namespace NodeExecutorEngine.Mock;

public static class Program
{
	public static void Main(string[] args)
	{
		var builder = Host.CreateApplicationBuilder(
			new HostApplicationBuilderSettings
			{
				Args = args,
				ContentRootPath = AppContext.BaseDirectory
			});

		var kafkaSettings =
			KafkaSettings.FromConfiguration(
				builder.Configuration);
		builder.Services.AddSingleton<ExecutorSimulator>();
bool journalEnabled = bool.Parse(
    builder.Configuration[
        "MockExecutor:EnableExecutionJournal"] ?? "false");

builder.Services.AddSingleton(
    new ExecutionJournal(journalEnabled));
		builder.Services.AddWolverine(
			ExtensionDiscovery.ManualOnly,
			options =>
			{
				KafkaMessaging.Configure(
			options,
			kafkaSettings,
			builder.Configuration);
			});

		using var host = builder.Build();

		_ = host.Services.GetRequiredService<ExecutorSimulator>();

		_ = host.Services.GetRequiredService<ExecutionJournal>();
		host.Run();
	}
}
