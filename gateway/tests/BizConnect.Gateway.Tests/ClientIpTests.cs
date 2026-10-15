using System.Net;
using BizConnect.Gateway.Security;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace BizConnect.Gateway.Tests;

public sealed class ClientIpTests
{
    [Theory]
    [InlineData("203.0.113.8", "203.0.113.8")]
    [InlineData("::ffff:203.0.113.8", "203.0.113.8")]
    [InlineData("2001:db8::4", "2001:db8::4")]
    public void ReplacesSpoofedHeaderWithSocketAddress(string socket, string expected)
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = IPAddress.Parse(socket);
        context.Request.Headers["X-Forwarded-For"] = "198.51.100.9, 192.0.2.7";
        context.Request.Headers["Forwarded"] = "for=198.51.100.9";
        PublicProxyHeaderPolicy.Sanitize(context.Request.Headers);
        PublicProxyHeaderPolicy.ForwardClientIp(context);
        Assert.Equal(expected, context.Request.Headers["X-Forwarded-For"].ToString());
        Assert.False(context.Request.Headers.ContainsKey("Forwarded"));
    }

    [Fact]
    public void DoesNotInventAddressWhenSocketAddressIsUnavailable()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers["X-Forwarded-For"] = "198.51.100.9";
        PublicProxyHeaderPolicy.Sanitize(context.Request.Headers);
        PublicProxyHeaderPolicy.ForwardClientIp(context);
        Assert.False(context.Request.Headers.ContainsKey("X-Forwarded-For"));
    }
}
