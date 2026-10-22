using System.Net.WebSockets;
using System.Text;
using BizConnect.Caching;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class RedisBackplaneFactAttribute : FactAttribute
{
    public RedisBackplaneFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BIZCONNECT_REDIS_TEST_ENV") is null)
            Skip = "Requires isolated Redis credentials.";
    }
}

public sealed class RedisTestHub : Hub { }

public sealed class RedisBackplaneTests
{
    [RedisBackplaneFact]
    public async Task Message_from_second_server_reaches_socket_connected_to_first_server()
    {
        var secrets = File.ReadAllLines(Environment.GetEnvironmentVariable("BIZCONNECT_REDIS_TEST_ENV")!)
            .Where(x => x.Contains('=')).Select(x => x.Split('=', 2)).ToDictionary(x => x[0], x => x[1]);
        // The runner provisions a disposable instance on a random loopback port.
        // Never silently fall back to the application's Redis control instance.
        var port = int.Parse(secrets["REDIS_CONTROL_PORT"], System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(port, 1024, 65535);
        var prefix = "backplane-test-" + Guid.NewGuid().ToString("N");
        async Task<WebApplication> Server()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Test" });
            builder.Logging.ClearProviders();
            builder.WebHost.UseKestrel().UseUrls("http://127.0.0.1:0");
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?> {
                ["Redis:SignalR:Enabled"] = "true", ["Redis:Control:Enabled"] = "true", ["Redis:KeyPrefix"] = prefix,
                ["Redis:Control:Connection"] = $"127.0.0.1:{port},password=" + secrets["REDIS_CONTROL_PASSWORD"] });
            builder.Services.AddBizConnectRedisBackplane(builder.Configuration, "Test", "test-hub");
            var app = builder.Build(); app.MapHub<RedisTestHub>("/hub"); await app.StartAsync(); return app;
        }
        await using var one = await Server();
        await using var two = await Server();
        using var client = new ClientWebSocket();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var uri = new Uri(one.Urls.Single().Replace("http://", "ws://") + "/hub");
        await client.ConnectAsync(uri, deadline.Token);
        await client.SendAsync(Encoding.UTF8.GetBytes("{\"protocol\":\"json\",\"version\":1}\u001e"), WebSocketMessageType.Text, true, deadline.Token);
        var buffer = new byte[4096];
        _ = await client.ReceiveAsync(buffer, deadline.Token); // Handshake acknowledgement from server one.
        await two.Services.GetRequiredService<IHubContext<RedisTestHub>>().Clients.All.SendAsync("RedisBackplaneVerified", "fixture-only", deadline.Token);
        var content = new StringBuilder();
        while (!content.ToString().Contains("RedisBackplaneVerified", StringComparison.Ordinal))
        {
            var frame = await client.ReceiveAsync(buffer, deadline.Token);
            Assert.NotEqual(WebSocketMessageType.Close, frame.MessageType);
            content.Append(Encoding.UTF8.GetString(buffer, 0, frame.Count));
        }
        Assert.Contains("fixture-only", content.ToString());
        client.Abort();
    }
}
