using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class HealthTests
{
    [Fact]
    public async Task Health_ReturnsOk_WithoutDatabaseConnection()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.ConfigureLogging(logging => logging.ClearProviders());
                builder.ConfigureServices(services => services.AddDataProtection().UseEphemeralDataProtectionProvider());
                builder.UseSetting("Jwt:Issuer", "test-issuer");
                builder.UseSetting("Jwt:Audience", "test-audience");
                builder.UseSetting("Jwt:SigningKey", "test-key-only-at-least-thirty-two-bytes-long");
                builder.UseSetting("ConnectionStrings:DefaultConnection",
                    "Host=127.0.0.1;Port=1;Database=community_event_db;Username=test;Password=test;Timeout=1");
            });
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}

