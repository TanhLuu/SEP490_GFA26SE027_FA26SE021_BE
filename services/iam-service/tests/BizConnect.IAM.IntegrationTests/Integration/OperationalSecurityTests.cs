using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BizConnect.IAM.Application.Abstractions;
using BizConnect.IAM.Infrastructure.Integration;
using BizConnect.IAM.IntegrationTests.Accounts;
using BizConnect.IAM.IntegrationTests.Authentication;
using BizConnect.IAM.IntegrationTests.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace BizConnect.IAM.IntegrationTests.Integration;
public sealed class OperationalSecurityTests
{
    private static WebApplicationFactory<Program> Offline(Action<IWebHostBuilder>? configure = null) => new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
    {
        builder.UseEnvironment("Testing");
        builder.WithTestAuthentication();
        builder.UseSetting("ConnectionStrings:DefaultConnection", "Host=127.0.0.1;Port=1;Database=iam_db;Username=test;Password=test;Timeout=1");
        configure?.Invoke(builder);
    });
    [Fact]
    [Trait("Suite", "API")]
    public async Task Safe_api_validation_rate_limit_and_dependency_readiness()
    {
        await using var factory = Offline();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "problem-123");
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { unknown = "private-marker" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Assert.Equal("problem-123", json.RootElement.GetProperty("correlationId").GetString());
        Assert.True(json.RootElement.TryGetProperty("traceId", out _));
        Assert.DoesNotContain("private-marker", body);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/accounts/me")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/accounts/me/sessions/not-a-uuid")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/mfa/enroll/totp/confirm", new { challengeToken = "invalid", factorId = "not-a-uuid", code = "000000" })).StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        await using var limited = Offline(b => b.UseSetting("AuthRateLimit:PermitLimit", "1"));
        using var limitedClient = limited.CreateClient();
        await limitedClient.PostAsJsonAsync("/api/auth/register", new { unknown = true });
        Assert.Equal(HttpStatusCode.TooManyRequests, (await limitedClient.PostAsJsonAsync("/api/auth/register", new { unknown = true })).StatusCode);
        await AssertReadinessDetectsTransportAndSchemaFailure();
    }

    private async Task AssertReadinessDetectsTransportAndSchemaFailure()
    {
        await using var fixture = new FixtureScope();
        await fixture.Value.InitializeAsync();
        await using var factory = new AccountApiFactory(fixture.Value);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/ready")).StatusCode);
        factory.Services.GetRequiredService<MessagingOptions>().Enabled = true;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        factory.Services.GetRequiredService<MessagingOptions>().Enabled = false;
        await using (var db = fixture.Value.CreateContext())
            await Microsoft.EntityFrameworkCore.RelationalDatabaseFacadeExtensions.ExecuteSqlRawAsync(db.Database, "ALTER TABLE inbox_message RENAME COLUMN producer_service TO damaged_column");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }

    private sealed class FixtureScope : IAsyncDisposable
    {
        public PostgresFixture Value { get; } = new();

        public ValueTask DisposeAsync() => new(Value.DisposeAsync());
    }
}
