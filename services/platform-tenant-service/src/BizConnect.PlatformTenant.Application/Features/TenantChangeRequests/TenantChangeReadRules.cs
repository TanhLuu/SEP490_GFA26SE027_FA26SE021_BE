using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Application.Common;

namespace BizConnect.PlatformTenant.Application.Features.TenantChangeRequests;
public static class TenantChangeReadRules
{
    public static TenantCurrentValues Current(Guid id, Tenant? tenant)
    {
        if (tenant is null)
            throw new NotFoundException($"Tenant '{id}' was not found.");
        var p = tenant.Profile ?? throw new NotFoundException($"TenantProfile for Tenant '{id}' was not found.");
        return new(tenant.LegalName, p.DisplayName, p.ShortName, p.ContactEmail, p.ContactPhone, p.AddressText, tenant.Status.ToString(), tenant.TaxId);
    }
}
