using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;

public sealed class PlatformListQueries(PlatformTenantDbContext db) : IPlatformListQueries
{
    public async Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct)
    {
        Validate(page, pageSize);
        var query = db.AssociationRegistrations.AsNoTracking().Where(r => r.SubmittedByAccountId == accountId);
        var total = await query.CountAsync(ct);
        var rows = await query.Include(r => r.RequestedPlanVersion).ThenInclude(v => v!.Plan)
            .OrderBy(r => r.AssociationRegistrationId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        var items = rows.Select(r => new AssociationRegistrationListItemResponse(r.AssociationRegistrationId,
            r.SubmittedByAccountId, r.LegalName, r.ShortName, r.Status,
            r.RequestedPlanVersion is not { } v ? null : new RequestedPlanVersionResponse(v.PlanVersionId, v.PlanId,
                v.Plan.Code, v.Plan.Name, v.VersionNo, v.PriceAmount, v.Currency, v.BillingPeriod, v.EffectiveFrom, v.EffectiveTo),
            r.SubmittedAt, r.CreatedAt, r.UpdatedAt, r.Version)).ToArray();
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct)
    {
        Validate(page, pageSize);
        if (tenantId.HasValue && !await db.Tenants.AnyAsync(t => t.TenantId == tenantId, ct)) throw new NotFoundException("Tenant was not found.");
        var query = db.SupportRequests.AsNoTracking().AsQueryable();
        if (tenantId.HasValue) query = query.Where(r => r.TenantId == tenantId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(r => r.SupportRequestId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new SupportRequestListItemResponse(r.SupportRequestId, r.TenantId, r.Category, r.Subject, r.Status, r.CreatedAt, r.ResolvedAt)).ToArrayAsync(ct);
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    private static void Validate(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100) throw new ApplicationValidationException("Page >= 1 and pageSize between 1 and 100 are required.");
    }
}
