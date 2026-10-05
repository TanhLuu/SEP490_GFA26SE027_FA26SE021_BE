using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Domain.Services;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence;

public sealed class TenantIdentityGenerator : ITenantIdentityGenerator
{
    public (Guid TenantId, string TenantCode) Generate(string? preferredName, string legalName)
    {
        var tenantId = Guid.NewGuid();
        return (tenantId, TenantCodeGenerator.Generate(preferredName, legalName, tenantId));
    }
}
