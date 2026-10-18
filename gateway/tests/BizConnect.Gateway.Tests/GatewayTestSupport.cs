using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BizConnect.Gateway.Tests;

internal static class RepositoryFiles
{
    public static string Root
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "gateway", "BizConnect.Gateway.sln")))
                    return directory.FullName;
                directory = directory.Parent;
            }
            throw new InvalidOperationException("Repository root not found.");
        }
    }

    public static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));
}

internal sealed record ReceivedRequest(string Method, string Path, string Query,
    string Authorization, string CorrelationId, string Body, string[] HeaderNames);

internal sealed class ControlledDownstream : IAsyncDisposable
{
    private readonly WebApplication app;
    public ConcurrentQueue<ReceivedRequest> Requests { get; } = new();
    public Uri Address { get; private set; } = null!;

    private ControlledDownstream(WebApplication app) => this.app = app;

    public static async Task<ControlledDownstream> StartAsync(int statusCode = 200,
        string responseBody = "controlled-downstream", string contentType = "text/plain",
        Dictionary<string, string>? responseHeaders = null, Func<HttpContext, Task>? handleRequest = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        var server = new ControlledDownstream(app);
        app.UseWebSockets();
        app.Run(async context =>
        {
            using var reader = new StreamReader(context.Request.Body);
            server.Requests.Enqueue(new ReceivedRequest(context.Request.Method,
                context.Request.Path.Value ?? "", context.Request.QueryString.Value ?? "",
                context.Request.Headers.Authorization.ToString(),
                context.Request.Headers["X-Correlation-ID"].ToString(), await reader.ReadToEndAsync(),
                context.Request.Headers.Keys.ToArray()));
            if (handleRequest is not null)
            {
                await handleRequest(context);
                return;
            }
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = contentType;
            if (responseHeaders is not null)
                foreach (var header in responseHeaders) context.Response.Headers[header.Key] = header.Value;
            await context.Response.WriteAsync(responseBody);
        });
        await app.StartAsync();
        server.Address = new Uri(app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single());
        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }
}

internal sealed class GatewayFactory(Uri downstream, string[]? allowedOrigins = null,
    string environment = "Testing", Dictionary<string, string?>? configurationOverrides = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var overrides = new Dictionary<string, string?>();
            for (var i = 0; i < 8; i++)
            {
                overrides[$"Routes:{i}:DownstreamScheme"] = "http";
                overrides[$"Routes:{i}:DownstreamHostAndPorts:0:Host"] = downstream.Host;
                overrides[$"Routes:{i}:DownstreamHostAndPorts:0:Port"] = downstream.Port.ToString();
            }
            for (var i = 0; i < (allowedOrigins?.Length ?? 0); i++)
                overrides[$"Cors:AllowedOrigins:{i}"] = allowedOrigins![i];
            if (configurationOverrides is not null)
                foreach (var entry in configurationOverrides) overrides[entry.Key] = entry.Value;
            configuration.AddInMemoryCollection(overrides);
        });
    }
}
