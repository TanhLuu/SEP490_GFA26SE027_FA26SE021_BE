using System.Net.WebSockets;
using System.Text;
using BizConnect.Gateway.Security;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BizConnect.Gateway.Tests;

public sealed class WebSocketProxyTests
{
    [Theory]
    [InlineData("/notification/hubs/notifications", 9)]
    [InlineData("/b2b-networking/hubs/b2b-messages", 8)]
    public async Task HubUpgradeAndMessagesCrossGatewayWithoutForwardingAuthorityHeaders(string path, int route)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await using var downstream = await ControlledDownstream.StartAsync(handleRequest: async context =>
        {
            Assert.True(context.WebSockets.IsWebSocketRequest);
            Assert.False(context.Request.Headers.ContainsKey("X-Role"));
            Assert.False(context.Request.Headers.ContainsKey("X-IAM-Delivery-Credential"));
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            var buffer = new byte[128];
            var received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
            await socket.SendAsync(new ArraySegment<byte>(buffer, 0, received.Count), received.MessageType,
                received.EndOfMessage, timeout.Token);
            await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", timeout.Token);
        });
        await using var factory = new GatewayFactory(downstream.Address, configurationOverrides: new()
        {
            [$"Routes:{route}:DownstreamScheme"] = "ws",
            [$"Routes:{route}:DownstreamHostAndPorts:0:Host"] = downstream.Address.Host,
            [$"Routes:{route}:DownstreamHostAndPorts:0:Port"] = downstream.Address.Port.ToString()
        });
        var client = factory.Server.CreateWebSocketClient();
        client.ConfigureRequest = request =>
        {
            request.Headers["X-Role"] = "SUPER_ADMIN";
            request.Headers["X-IAM-Delivery-Credential"] = "untrusted-test-value";
        };
        using var connection = await client.ConnectAsync(new Uri("ws://localhost" + path), timeout.Token);
        var payload = Encoding.UTF8.GetBytes("notification-or-chat");
        await connection.SendAsync(new ArraySegment<byte>(payload), WebSocketMessageType.Text, true, timeout.Token);
        var reply = new byte[128];
        var result = await connection.ReceiveAsync(new ArraySegment<byte>(reply), timeout.Token);
        Assert.Equal(WebSocketMessageType.Text, result.MessageType);
        Assert.Equal("notification-or-chat", Encoding.UTF8.GetString(reply, 0, result.Count));
        await connection.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", timeout.Token);
        var receipt = Assert.Single(downstream.Requests);
        Assert.Equal(path[(path.IndexOf("/hubs/", StringComparison.Ordinal))..], receipt.Path);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SanitationKeepsOnlyValidatedUpgradeFramingAndStillRemovesNominatedHeaders(bool upgrade)
    {
        IHeaderDictionary headers = new HeaderDictionary
        {
            ["Connection"] = "keep-alive, Upgrade, X-Untrusted-Hop",
            ["Upgrade"] = "websocket",
            ["X-Untrusted-Hop"] = "remove",
            ["Keep-Alive"] = "timeout=5",
            ["X-Role"] = "SUPER_ADMIN",
            ["Authorization"] = "Bearer test-only"
        };
        PublicProxyHeaderPolicy.Sanitize(headers, upgrade);
        Assert.Equal(upgrade ? "Upgrade" : "", headers.Connection.ToString());
        Assert.Equal(upgrade ? "websocket" : "", headers.Upgrade.ToString());
        Assert.False(headers.ContainsKey("X-Untrusted-Hop"));
        Assert.False(headers.ContainsKey("Keep-Alive"));
        Assert.False(headers.ContainsKey("X-Role"));
        Assert.Equal("Bearer test-only", headers.Authorization.ToString());
        headers["Access-Control-Allow-Origin"] = "*";
        PublicProxyHeaderPolicy.SanitizeResponse(headers, upgrade);
        Assert.Equal(upgrade ? "Upgrade" : "", headers.Connection.ToString());
        Assert.Equal(upgrade ? "websocket" : "", headers.Upgrade.ToString());
        Assert.False(headers.ContainsKey("Access-Control-Allow-Origin"));
    }
}
