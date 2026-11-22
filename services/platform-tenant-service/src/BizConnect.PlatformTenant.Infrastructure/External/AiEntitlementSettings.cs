
using BizConnect.PlatformTenant.Application.Features.AiEntitlements;
using Microsoft.Extensions.Configuration;

namespace BizConnect.PlatformTenant.Infrastructure.External;
public sealed class AiEntitlementSettings(IConfiguration configuration) : IAiEntitlementSettings
{
    public int ValiditySeconds => configuration.GetValue("AiEntitlement:ValiditySeconds", 120);
}
