using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using IPNetwork = Microsoft.AspNetCore.HttpOverrides.IPNetwork;

namespace BizConnect.Http;

/// <summary>The caller's address behind our own proxies: whose X-Forwarded-For is believed and what counts as one
/// caller. After UseForwardedHeaders it is <c>HttpContext.Connection.RemoteIpAddress</c>.</summary>
public static class ClientAddress
{
    /// <summary>Believes X-Forwarded-For only from <c>ForwardedHeaders:KnownProxies</c> (addresses) and
    /// <c>ForwardedHeaders:KnownNetworks</c> (CIDR). With neither, a forwarded header is ignored.</summary>
    public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration, bool trustLoopback = false) =>
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardLimit = 1;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var network in Networks(configuration, "ForwardedHeaders:KnownNetworks")) options.KnownNetworks.Add(network);
            foreach (var value in configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [])
                options.KnownProxies.Add(IPAddress.TryParse(value, out var proxy) ? proxy
                    : throw new InvalidOperationException("ForwardedHeaders:KnownProxies must contain IP addresses."));
            if (trustLoopback)
            {
                options.KnownProxies.Add(IPAddress.Loopback);
                options.KnownProxies.Add(IPAddress.IPv6Loopback);
            }
            // Never enable forwarding with empty trust lists: the framework would then trust every sender.
            options.ForwardedHeaders = options.KnownNetworks.Count + options.KnownProxies.Count == 0 ? ForwardedHeaders.None
                : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        });

    public static IPNetwork[] Networks(IConfiguration configuration, string key) =>
        (configuration.GetSection(key).Get<string[]>() ?? []).Select(value => IPNetwork.TryParse(value, out var network) ? network
            : throw new InvalidOperationException($"{key} must contain networks such as 172.16.0.0/12.")).ToArray();

    public static bool IsIn(IPAddress address, IPNetwork[] networks)
    {
        var plain = Plain(address);
        return networks.Any(network => network.Contains(plain));
    }

    /// <summary>One caller is one IPv4 address, or the /64 of an IPv6 address: a single connection owns all of it.</summary>
    public static string Key(IPAddress address)
    {
        address = Plain(address);
        if (address.AddressFamily != AddressFamily.InterNetworkV6) return address.ToString();
        var bytes = address.GetAddressBytes();
        bytes.AsSpan(8).Clear();
        return new IPAddress(bytes) + "/64";
    }

    private static IPAddress Plain(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
