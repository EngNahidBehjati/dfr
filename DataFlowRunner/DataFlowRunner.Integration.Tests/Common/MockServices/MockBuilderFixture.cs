using Microsoft.AspNetCore.Builder;
using Xunit;
using MockProgram = DataFlowBuilder.Mock.Program;

namespace DataFlowRunner.Integration.Tests.Common.MockServices;

public sealed class MockBuilderFixture : IAsyncLifetime
{
    private WebApplication? _application;
    private DirectoryInfo? _contentRoot;

    public Uri BaseAddress =>
        new(
            _application?.Urls.Single()
            ?? throw new InvalidOperationException(
                "Mock Builder has not been started."));

    public async Task InitializeAsync()
    {
        _contentRoot = Directory.CreateTempSubdirectory(
            "dfr-mock-builder-");

        try
        {
            _application = MockProgram.BuildApplication(
                new WebApplicationOptions
                {
                    ApplicationName =
                        typeof(MockProgram).Assembly.GetName().Name,

                    ContentRootPath = _contentRoot.FullName,

                    EnvironmentName = "Production",

                    Args =
                    [
                        "--urls",
                        "http://127.0.0.1:0"
                    ]
                });

            await _application.StartAsync()
                .ConfigureAwait(true);
        }
        catch
        {
            await DisposeAsync().ConfigureAwait(true);
            throw;
        }
    }

    public HttpClient CreateClient()
    {
        return new HttpClient
        {
            BaseAddress = BaseAddress,
            Timeout = TimeSpan.FromSeconds(10)
        };
    }

    public async Task DisposeAsync()
    {
        try
        {
            if (_application is not null)
            {
                try
                {
                    await _application.StopAsync()
                        .ConfigureAwait(true);
                }
                finally
                {
                    await _application.DisposeAsync()
                        .ConfigureAwait(true);

                    _application = null;
                }
            }
        }
        finally
        {
            _contentRoot?.Delete(recursive: true);
            _contentRoot = null;
        }
    }
}
