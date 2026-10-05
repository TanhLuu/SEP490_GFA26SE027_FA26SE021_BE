using BizConnect.CompanyMembership.Application.Business;
namespace BizConnect.CompanyMembership.Infrastructure.Identity;

// Audited Platform branch exposes operator/admin APIs, not a compatible trusted Company-consumer
// Tenant-status contract. Do not repurpose admin credentials, query its DB, or fake ACTIVE evidence.
// The Phase3 prompt explicitly permits NOT VERIFIED where no supported contract exists.
public sealed class UnverifiedTargetTenantValidation : ITargetTenantValidation
{
    public Task<TargetTenantState> ValidateAsync(Guid tenantId, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(TargetTenantState.NOT_VERIFIED);
    }
}
