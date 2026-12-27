using System.Net;
using BizConnect.Http;
using IPNetwork = Microsoft.AspNetCore.HttpOverrides.IPNetwork;

namespace BizConnect.Gateway.Security;

/// <summary>Who is calling, when Cloudflare and Traefik stand in front of the Gateway. UseForwardedHeaders has already
/// replaced Traefik by the address that connected to it. When that is Cloudflare, the visitor is in CF-Connecting-IP,
/// which Cloudflare always overwrites; from anyone else that header is a claim and is ignored.</summary>
public sealed class CallerAddress(IPNetwork[] proxies, IPNetwork[] cloudflare, bool tunnel)
{
    private static readonly object KeyItem = new();

    public static CallerAddress Create(IConfiguration configuration) => new(
        ClientAddress.Networks(configuration, "ForwardedHeaders:KnownNetworks"),
        ClientAddress.Networks(configuration, "Cloudflare:Networks"),
        // Traefik published on loopback only: a Cloudflare tunnel on the same machine is the one way in.
        (configuration["Cloudflare:EntryPort"] ?? "").StartsWith("127.0.0.1:", StringComparison.Ordinal));

    public void Resolve(HttpContext context)
    {
        if (context.Connection.RemoteIpAddress is not { } address) return;
        var ownProxy = ClientAddress.IsIn(address, proxies);
        if (ClientAddress.IsIn(address, cloudflare) || (ownProxy && tunnel))
        {
            if (!IPAddress.TryParse(context.Request.Headers["CF-Connecting-IP"], out var visitor)) return;
            context.Connection.RemoteIpAddress = address = visitor;
        }
        else if (ownProxy) return;
        context.Items[KeyItem] = ClientAddress.Key(address);
    }

    /// <summary>Null when only a proxy is known: a limit counted on it would be shared by everyone behind it.</summary>
    public static string? Key(HttpContext context) => context.Items[KeyItem] as string;
}
