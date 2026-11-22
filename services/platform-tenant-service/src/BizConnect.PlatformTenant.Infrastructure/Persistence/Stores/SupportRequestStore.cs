using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Domain.Entities;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class SupportRequestStore(PlatformTenantDbContext db) : ISupportRequestStore
{
    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) => db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id, ct);
    public Task<string?> RecipientNameAsync(Guid tenant, CancellationToken ct) => db.TenantProfiles.Where(x => x.TenantId == tenant).Select(x => (string? )x.DisplayName).SingleOrDefaultAsync(ct);
    private async Task<SupportRequestData> WithRecipientAsync(SupportRequest entity, CancellationToken ct) => new(entity,
        entity.RecipientTenantId is { } recipient ? await RecipientNameAsync(recipient, ct) : null);
    public async Task<SupportRequestData?> GetCompanyRequestAsync(Guid companyId, Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.RequesterCompanyId == companyId && x.SupportRequestId == id, ct);
        return row is null ? null : await WithRecipientAsync(row, ct);
    }

    public async Task<SupportRequestData?> GetTenantRequestAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SupportRequestId == id, ct);
        return row is null ? null : new SupportRequestData(row);
    }

    public async Task<SupportRequestData?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.SupportRequestId == id && x.RecipientTenantId == null, ct);
        return row is null ? null : new SupportRequestData(row);
    }
}
