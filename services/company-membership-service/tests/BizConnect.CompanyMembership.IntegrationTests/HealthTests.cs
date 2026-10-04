using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace BizConnect.CompanyMembership.IntegrationTests;

public sealed class HealthTests
{
    // Assertion step composed by a named risk workflow; not independently discovered.
    public async Task Health_ReturnsOk_WithoutDatabaseConnection()
    {
        await using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseEnvironment("Testing");
                builder.UseSetting("ConnectionStrings:DefaultConnection",
                    "Host=127.0.0.1;Port=1;Database=company_membership_db;Username=test;Password=test;Timeout=1");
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

