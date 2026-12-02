using Microsoft.Extensions.Configuration;
using DataFlowRunner.Common.DataFlowBuilderConfiguration.Options;
using DataFlowRunner.DataFlowAuthorization.Abstractions;
using DataFlowRunner.Common.Authentication.Abstractions;
using DataFlowRunner.Common.Authentication.Models;
using DataFlowRunner.Integration.Tests.Common.Constants;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Wolverine;

namespace DataFlowRunner.Integration.Tests.Common;

internal static class WebApplicationFactoryCreator
{
	public static WebApplicationFactory<Program> Create(
    string? dataFlowBuilderAddress = null,
    string? amAddress = null,
    bool skipDataFlowAuthorization = true,
    bool useRealKafka = false)
{
    return new WebApplicationFactory<Program>()
        .WithWebHostBuilder(builder =>
        {
            builder.UseSetting("OpenTelemetry:Enabled", "false");

            ConfigureAccessManagement(builder, amAddress);

            ConfigureServices(builder, dataFlowBuilderAddress, useRealKafka);

            ConfigureLogging(builder);

            if (skipDataFlowAuthorization)
            {
                SkipDataFlowExecutionAuthorization(builder);
            }
        });
}

	private static void SkipDataFlowExecutionAuthorization(IWebHostBuilder builder)
	{
		builder.ConfigureTestServices(services =>
		{
			services.RemoveAll<IDataFlowExecutionAuthorizerClient>();
			services.AddSingleton(Substitute.For<IDataFlowExecutionAuthorizerClient>());
		});
	}

	private static void ConfigureAuthenticatedUser(
    IServiceCollection services)
{
    services.RemoveAll<IAuthenticatedUserProvider>();

    IAuthenticatedUserProvider authenticatedUserProvider =
        Substitute.For<IAuthenticatedUserProvider>();

    authenticatedUserProvider
        .GetCurrentUserId(Arg.Any<CancellationToken>())
        .Returns(Task.FromResult(
            new UserId(
                Guid.Parse(
                    AccessManagementTestConstants.TestRoleId))));

    services.AddSingleton<IAuthenticatedUserProvider>(
        authenticatedUserProvider);
}
	
	private static void ConfigureServices(
    IWebHostBuilder builder,
    string? dataFlowBuilderAddress,
    bool useRealKafka)
{
    builder.ConfigureTestServices(services =>
    {
        ConfigureDataFlowBuilder(
            services, dataFlowBuilderAddress);

        ConfigureAuthenticatedUser(services);

        if (! useRealKafka)
	{
	    services.RemoveAll<IWolverineExtension>();
	
            services.AddSingleton<
                 IWolverineExtension,
                 TestsWolverineExtension>();
	 }
    });
	}
	private static void ConfigureDataFlowBuilder(IServiceCollection services, string? dataFlowBuilderAddress)
	{
		if (dataFlowBuilderAddress is null) return;

		services.Configure<DataFlowBuilderEndpoint>(options =>
		{
			options.BaseUrl = dataFlowBuilderAddress;
		});
	}

	private static void ConfigureAccessManagement(
    IWebHostBuilder builder,
    string? amAddress)
	{
    builder.ConfigureAppConfiguration((_, configuration) =>
    {
        configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["AppSettings:AccessManagement:BaseUrl"] =
                    amAddress ?? "http://127.0.0.1:1",

                ["AppSettings:AccessManagement:EngineVersion"] =
                    "test",

                ["AppSettings:AccessManagement:DiaTargetSystemId"] =
                    "11111111-1111-4111-8111-111111111111"
            });
    });
}
	private static void ConfigureLogging(IWebHostBuilder builder)
	{
		builder.ConfigureLogging(logging =>
		{
			logging.ClearProviders();
			logging.AddConsole();
		});
	}
}
