using JasperFx.Resources;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;

namespace DataFlowRunner.Tests.DependencyInjection;

public class ServiceProviderCreationTests
{
	[Fact]
	public void ServiceProviderCreation_ShouldNotThrowException_WhenServiceProviderCreated()
	{
		// Arrange
		using WebApplicationFactory<Program> webApplicationFactory =
			new WebApplicationFactory<Program>()
				.WithWebHostBuilder(builder =>
				{
					builder.UseSetting("OpenTelemetry:Enabled", "false");

					builder.ConfigureAppConfiguration((_, configuration) =>
					{
						configuration.AddInMemoryCollection(
							new Dictionary<string, string?>
							{
								["AppSettings:AccessManagement:BaseUrl"] =
									"http://localhost:5001",

								["AppSettings:AccessManagement:EngineVersion"] =
									"test",

								["AppSettings:AccessManagement:DiaTargetSystemId"] =
									"11111111-1111-4111-8111-111111111111"
							});
					});

					builder.ConfigureTestServices(
						RemoveWolverineResourceSetupHostService);
				});

		// Act
		Func<IServiceProvider> act = () => webApplicationFactory.Services;

		// Assert
		act.Should().NotThrow();
	}

	private static void RemoveWolverineResourceSetupHostService(IServiceCollection services)
	{
		var resourceSetupHostServiceDescriptors = services
			.Where(d =>
				d.ServiceType == typeof(IHostedService) &&
				d.ImplementationType == typeof(ResourceSetupHostService))
			.ToList();

		foreach (ServiceDescriptor descriptor in resourceSetupHostServiceDescriptors)
		{
			services.Remove(descriptor);
		}
	}
}
