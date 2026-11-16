using System.Net;
using System.Text.Json;
using BizConnect.Gateway.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Xunit;
namespace BizConnect.Gateway.IntegrationTests;

// Feature 6 "Accounts, sign-in and sessions" of the Test Report: the public entry point in front of IAM.
public sealed class GatewayTests
{
    private sealed class Factory(int downstreamPort) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory); while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props"))) dir = dir.Parent;
            builder.UseContentRoot(Path.Combine(dir!.FullName, "gateway/src/BizConnect.Gateway")).UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, c) =>
            {
                // Never allow a test request to reach configured application services.
                c.Sources.Clear();
                c.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:Enabled"] = "false",
                    ["Redis:Enabled"] = "false",
                    ["Routes:0:UpstreamPathTemplate"] = "/{service}/{everything}",
                    ["Routes:0:DownstreamPathTemplate"] = "/{service}/{everything}",
                    ["Routes:0:DownstreamScheme"] = "http",
                    ["Routes:0:DownstreamHostAndPorts:0:Host"] = "127.0.0.1",
                    ["Routes:0:DownstreamHostAndPorts:0:Port"] = downstreamPort.ToString(),
                });
            });
        }
    }
    private static async Task<WebApplication> Backend(Action called)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Test" });
        builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, 0));
        var app = builder.Build();
        app.Run(async context => { called(); await context.Response.WriteAsJsonAsync(context.Request.Headers.ToDictionary(x => x.Key, x => x.Value.ToString())); });
        await app.StartAsync(); return app;
    }
    [Fact(DisplayName = "IT-GATEWAY-001: The public gateway refuses internal paths, including encoded variants, before forwarding")]
    public async Task IT_GATEWAY_001_InternalPathsAreBlocked()
    {
        var calls = 0;
        await using var backend = await Backend(() => Interlocked.Increment(ref calls));
        await using var factory = new Factory(new Uri(backend.Urls.Single()).Port); using var client = factory.CreateClient(new() { AllowAutoRedirect = false });
        foreach (var path in new[] { "/iam/api/internal/accounts", "/billing-payment/internal/test", "/community-event/api/%69nternal/private", "/iam/api/internal/../internal/private", "/iam/BizConnect.IAM.Grpc/Call" })
        { using var response = await client.GetAsync(path); Assert.Equal(HttpStatusCode.NotFound, response.StatusCode); }
        using var options = new HttpRequestMessage(HttpMethod.Options, "/iam/api/internal/accounts"); options.Headers.Add("Origin", "http://localhost:5173"); options.Headers.Add("Access-Control-Request-Method", "POST");
        using var preflight = await client.SendAsync(options); Assert.Equal(HttpStatusCode.NotFound, preflight.StatusCode);
        Assert.Equal(0, Volatile.Read(ref calls));
    }
    [Fact(DisplayName = "IT-GATEWAY-002: Forged account and association headers are removed before the request reaches a service")]
    public async Task IT_GATEWAY_002_ForgedHeadersAreRemoved()
    {
        var calls = 0;
        await using var backend = await Backend(() => Interlocked.Increment(ref calls));
        await using var factory = new Factory(new Uri(backend.Urls.Single()).Port);
        using var client = factory.CreateClient(); using var request = new HttpRequestMessage(HttpMethod.Get, "/iam/echo");
        request.Headers.Add("X-Account-Id", Guid.NewGuid().ToString()); request.Headers.Add("X-Tenant-Id", Guid.NewGuid().ToString()); request.Headers.Authorization = new("Bearer", "opaque-client-token");
        using var response = await client.SendAsync(request); var headers = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Equal(1, Volatile.Read(ref calls));
        Assert.False(headers.TryGetProperty("X-Account-Id", out _)); Assert.False(headers.TryGetProperty("X-Tenant-Id", out _)); Assert.True(headers.TryGetProperty("Authorization", out _));
    }
}
