using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Enums;
using Microsoft.EntityFrameworkCore;
namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class AssociationSupportInbox(PlatformTenantDbContext db) : IAssociationSupportInbox
{
    public async Task<IReadOnlyList<SupportRecipient>> RecipientsAsync(IReadOnlySet<Guid> ids, CancellationToken ct) =>
        await (from t in db.Tenants.AsNoTracking() join p in db.TenantProfiles.AsNoTracking() on t.TenantId equals p.TenantId
            where ids.Contains(t.TenantId) && (t.Status == TenantStatus.ACTIVE || t.Status == TenantStatus.SUSPENDED)
            orderby p.DisplayName select new SupportRecipient(t.TenantId, p.DisplayName)).ToArrayAsync(ct);
    public async Task<SupportRequestResponse?> GetAsync(Guid tenantId, Guid requestId, CancellationToken ct)
    {
        var row = await db.SupportRequests.AsNoTracking().Include(x => x.AccessGrants)
            .SingleOrDefaultAsync(x => x.RecipientTenantId == tenantId && x.SupportRequestId == requestId, ct);
        if (row is null) return null;
        var name = await db.TenantProfiles.Where(x => x.TenantId == tenantId).Select(x => x.DisplayName).SingleOrDefaultAsync(ct);
        return SupportRepository.Map(row) with { RecipientName = name };
    }
    public async Task<PagedResponse<SupportRequestListItemResponse>> ListAsync(Guid tenantId, int page, int size, CancellationToken ct)
    {
        if (page < 1 || page > 10000 || size < 1 || size > 100) throw new ApplicationValidationException("Invalid pagination.");
        var query = db.SupportRequests.AsNoTracking().Where(x => x.RecipientTenantId == tenantId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(x => x.CreatedAt).ThenBy(x => x.SupportRequestId).Skip((page-1)*size).Take(size)
            .Select(x => new SupportRequestListItemResponse(x.SupportRequestId, x.TenantId, x.Category.ToString(), x.Subject, x.Status, x.CreatedAt, x.ResolvedAt, x.RequesterCompanyId, x.RecipientTenantId, null)).ToArrayAsync(ct);
        return new(items, page, size, total, (int)Math.Ceiling(total/(double)size));
    }
}
