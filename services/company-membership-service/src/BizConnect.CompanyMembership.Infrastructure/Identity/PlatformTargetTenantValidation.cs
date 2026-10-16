using BizConnect.CompanyMembership.Application.Business;
namespace BizConnect.CompanyMembership.Infrastructure.Identity;
public sealed class PlatformTargetTenantValidation(IPlatformMembershipQuota source) : ITargetTenantValidation
{
    public async Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct)
    {
        try { await source.LimitAsync(tenantId, ct); return TargetTenantState.ACTIVE; }
        catch (BusinessException error) when (error.Code == "PLATFORM_OPERATIONAL_ACCESS_DENIED") { return TargetTenantState.NOT_ACTIVE; }
    }
}
