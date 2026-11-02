using BizConnect.PlatformTenant.Application.Features.AssociationVerification;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace BizConnect.PlatformTenant.API.Extensions;
public static class AuditForwarding
{
    public static IServiceCollection AddAuditForwarding(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            options.ForwardLimit = 1;
            options.KnownNetworks.Clear();
            options.KnownProxies.Clear();
            options.KnownProxies.Add(IPAddress.Loopback);
            options.KnownProxies.Add(IPAddress.IPv6Loopback);
            foreach (var value in configuration.GetSection("Audit:KnownProxies").Get<string[]>() ?? [])
            {
                if (!IPAddress.TryParse(value, out var address))
                    throw new InvalidOperationException("Audit:KnownProxies must contain IP addresses.");
                options.KnownProxies.Add(address);
            }
        });
        return services;
    }
}
