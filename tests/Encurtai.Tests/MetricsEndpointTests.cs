using Encurtai.Api.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Encurtai.Tests;

public sealed class MetricsEndpointTests : IClassFixture<MetricsApiFactory>
{
    private readonly HttpClient _client;

    public MetricsEndpointTests(MetricsApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task GetMetrics_ReturnsPrometheusMetrics()
    {
        using var response = await _client.GetAsync("/metrics");
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.True(
            body.Contains("http_requests_received_total", StringComparison.Ordinal)
            || body.Contains("encurtai_", StringComparison.Ordinal));
    }
}

public sealed class MetricsApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Mongo"] = "mongodb://localhost:27017",
                ["Mongo:Database"] = "encurtai-tests"
            }));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IUrlStore>();
            services.AddSingleton<IUrlStore, InMemoryUrlStore>();
        });
    }
}
