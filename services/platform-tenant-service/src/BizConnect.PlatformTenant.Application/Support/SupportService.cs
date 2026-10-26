using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Tenants;

namespace BizConnect.PlatformTenant.Application.Support;

public sealed class SupportService(ISupportRepository repository, ITenantAccessAuthorizer access,
    ICurrentAccount account, TimeProvider clock) : ISupportService
{
    public async Task<SupportRequestResponse> CreateAsync(Guid tenantId, CreateSupportRequest request, CancellationToken ct)
    {
        if (account.IsSuperAdmin) throw new ForbiddenException("Use the platform support workspace.");
        access.EnsureTenantAccess(tenantId, TenantPermissions.SupportCreate);
        if (request.RecipientTenantId is not null) throw new ApplicationValidationException("Association requests are sent to BizConnect.");
        return await repository.CreateAsync(tenantId, account.AccountId ?? throw new ForbiddenException("An authenticated account is required."), request, clock.GetUtcNow(), ct);
    }
    public async Task<SupportRequestResponse> GetTenantRequestAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        access.EnsureTenantAccess(tenantId, TenantPermissions.SupportRead);
        return await repository.GetTenantRequestAsync(tenantId, id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
    public async Task<SupportRequestResponse> GetByIdAsync(Guid id, CancellationToken ct)
    {
        if (!account.IsSuperAdmin) throw new ForbiddenException("Super Admin is required.");
        return await repository.GetByIdAsync(id, ct) ?? throw new NotFoundException("Support request was not found.");
    }
}
