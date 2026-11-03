using Microsoft.Extensions.Configuration;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantFeatures;
using BizConnect.PlatformTenant.Application.Features.TenantOperations.Queries.ResolveTenantQuotas;
using BizConnect.PlatformTenant.Domain.Entities;
using MediatR;

namespace BizConnect.PlatformTenant.Infrastructure.External;
public sealed class AiEntitlementSettings(IConfiguration configuration) : IAiEntitlementSettings
{
    public int ValiditySeconds => configuration.GetValue("AiEntitlement:ValiditySeconds", 120);
}
