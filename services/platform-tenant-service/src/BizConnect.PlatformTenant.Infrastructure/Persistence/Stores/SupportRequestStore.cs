using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class SupportRequestStore(PlatformTenantDbContext db) : ISupportRequestStore
{
    public Task<Tenant?> TenantAsync(Guid id, CancellationToken ct) => db.Tenants.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == id, ct);
    public Task<string?> RecipientNameAsync(Guid tenant, CancellationToken ct) => db.TenantProfiles.Where(x => x.TenantId == tenant).Select(x => (string? )x.DisplayName).SingleOrDefaultAsync(ct);
    private async Task<SupportRequestResponse> WithRecipientAsync(SupportRequest entity, CancellationToken ct) => SupportRules.View(entity)with
    {
        RecipientName = entity.RecipientTenantId is { } recipient ? await db.TenantProfiles.Where(x => x.TenantId == recipient).Select(x => x.DisplayName).SingleOrDefaultAsync(ct) : null
    };
    public async Task<SupportRequestResponse?> GetCompanyRequestAsync(Guid companyId, Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.RequesterCompanyId == companyId && x.SupportRequestId == id, ct);
        return row is null ? null : await WithRecipientAsync(row, ct);
    }

    public async Task<SupportRequestResponse?> GetTenantRequestAsync(Guid tenantId, Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.SupportRequestId == id, ct);
        return row is null ? null : SupportRules.View(row);
    }

    public async Task<SupportRequestResponse?> GetByIdAsync(Guid id, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().SingleOrDefaultAsync(x => x.SupportRequestId == id && x.RecipientTenantId == null, ct);
        return row is null ? null : SupportRules.View(row);
    }
}
