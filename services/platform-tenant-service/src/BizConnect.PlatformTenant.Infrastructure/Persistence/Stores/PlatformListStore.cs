using Microsoft.EntityFrameworkCore;
using BizConnect.PlatformTenant.Application.Features.TenantSites;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Application.Common;

using BizConnect.PlatformTenant.Application.Features.AssociationRegistrations;
using BizConnect.PlatformTenant.Domain.Enums;

namespace BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
public sealed class PlatformListStore(PlatformTenantDbContext db, TimeProvider clock) : IPlatformListStore
{
    public async Task<PagedResponse<AssociationRegistrationListItemResponse>> GetMyRegistrationsAsync(Guid accountId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.AssociationRegistrations.AsNoTracking().Where(r => r.SubmittedByAccountId == accountId);
        var total = await query.CountAsync(ct);
        var rows = await query.Include(r => r.RequestedPlanVersion).ThenInclude(v => v!.Plan).OrderBy(r => r.AssociationRegistrationId).Skip((page - 1) * pageSize).Take(pageSize).ToArrayAsync(ct);
        var activation = await AssociationRegistrationStore.ReadActivationStatesAsync(db, accountId, rows.Select(r => r.AssociationRegistrationId).ToArray(), clock.GetUtcNow(), ct);
        var items = rows.Select(r => new AssociationRegistrationListItemResponse(r.AssociationRegistrationId, r.SubmittedByAccountId, r.LegalName, r.ShortName, r.Status, r.RequestedPlanVersion is not { } v ? null : new RequestedPlanVersionResponse(v.PlanVersionId, v.PlanId, v.Plan.Code, v.Plan.Name, v.VersionNo, v.PriceAmount, v.BillingPeriod, v.EffectiveFrom, v.EffectiveTo), r.CreatedAt, r.UpdatedAt, r.Version, activation.GetValueOrDefault(r.AssociationRegistrationId))).ToArray();
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct, SupportRequestFilter? filter = null)
    {
        var query = db.SupportRequests.AsNoTracking().Where(r => r.RecipientTenantId == null);
        if (tenantId.HasValue)
            query = query.Where(r => r.TenantId == tenantId);
        if (filter is not null)
        {
            if (filter.Status is { } status)
            {
                query = query.Where(r => r.Status == status);
            }

            if (filter.Channel is { } channel)
            {
                query = channel == SupportChannel.AA_TO_SA ? query.Where(r => r.TenantId != null) : query.Where(r => r.RequesterCompanyId != null);
            }

            var term = filter.Search?.Trim();
            if (!string.IsNullOrEmpty(term))
                query = query.Where(r => r.Subject.ToLower().Contains(term.ToLower()));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.SupportRequestId).Skip((page - 1) * pageSize).Take(pageSize).Select(SupportListItem).ToArrayAsync(ct);
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    // The newest reply (system lines left out) tells each side whose turn it is without opening the request.
    private System.Linq.Expressions.Expression<Func<BizConnect.PlatformTenant.Domain.Entities.SupportRequest, SupportRequestListItemResponse>> SupportListItem =>
        r => new SupportRequestListItemResponse(
            r.SupportRequestId, r.TenantId, r.Subject, r.Status, r.CreatedAt, r.ResolvedAt, r.RequesterCompanyId, r.RecipientTenantId,
            db.TenantProfiles.Where(p => p.TenantId == r.RecipientTenantId).Select(p => p.DisplayName).FirstOrDefault(),
            db.SupportMessages.Where(m => m.SupportRequestId == r.SupportRequestId && m.AuthorRole != SupportAuthorRole.SYSTEM).OrderByDescending(m => m.CreatedAt).Select(m => (SupportAuthorRole?)m.AuthorRole).FirstOrDefault(),
            db.SupportMessages.Where(m => m.SupportRequestId == r.SupportRequestId && m.AuthorRole != SupportAuthorRole.SYSTEM).Max(m => (DateTimeOffset?)m.CreatedAt));

    public async Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid companyId, int page, int pageSize, CancellationToken ct)
    {
        var query = db.SupportRequests.AsNoTracking().Where(r => r.RequesterCompanyId == companyId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.SupportRequestId).Skip((page - 1) * pageSize).Take(pageSize).Select(SupportListItem).ToArrayAsync(ct);
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    // Only ACTIVE tenants are operational associations; pending/provisioning/closing/closed stay hidden.
    // Exposes the public display identity only (no contacts, registration or subscription data).
    public async Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var term = search?.Trim();
        var query =
            from t in db.Tenants.AsNoTracking()join p in db.TenantProfiles.AsNoTracking()on t.TenantId equals p.TenantId
            where t.Status == TenantStatus.ACTIVE
            select new
            {
                t.TenantId,
                p.DisplayName,
                p.ShortName,
                LegalVerifiedAt = db.AssociationVerifications.Where(v => v.TenantId == t.TenantId && v.Status == BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus.APPROVED).Max(v => v.DecidedAt)
            };
        if (!string.IsNullOrEmpty(term))
        {
            var matches = MatchingAssociationIds(term);
            query = query.Where(x => matches.Contains(x.TenantId));
        }

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.DisplayName).ThenBy(x => x.TenantId).Skip((page - 1) * pageSize).Take(pageSize).Select(x => new AssociationDirectoryItemResponse(x.TenantId, x.DisplayName, x.ShortName, x.LegalVerifiedAt)).ToArrayAsync(ct);
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    // PostgreSQL NFD separates Vietnamese accents from the base letters. Đ/đ need explicit mapping.
    // Use the same key on both sides and keep filtering in SQL before counting and paging.
    private IQueryable<Guid> MatchingAssociationIds(string term)
    {
        const string marks = "Đđ\u0300\u0301\u0302\u0303\u0306\u0309\u031b\u0323";
        const string spaces = "[[:space:]\u00a0\u200b\u202f]+";
        return db.Database.SqlQuery<Guid>($"""
            SELECT p.tenant_id AS "Value"
            FROM tenant_profiles p JOIN tenants t ON t.tenant_id = p.tenant_id
            CROSS JOIN (SELECT lower(translate(normalize(regexp_replace({term}, {spaces}, '', 'g'), NFD), {marks}, 'dd')) AS needle) q
            WHERE q.needle <> '' AND EXISTS (
                SELECT 1 FROM (VALUES (p.display_name), (p.short_name), (t.subdomain)) AS names(name)
                WHERE strpos(lower(translate(normalize(regexp_replace(names.name, {spaces}, '', 'g'), NFD), {marks}, 'dd')), q.needle) > 0
            )
            """);
    }

    public async Task<AssociationColorsResponse?> GetAssociationColorsAsync(Guid tenantId, CancellationToken ct)
    {
        // Like the directory, only expose visual identity for ACTIVE associations.
        // This does not grant workspace or membership authorization.
        var query =
            from tenant in db.Tenants.AsNoTracking()
            where tenant.TenantId == tenantId && tenant.Status == TenantStatus.ACTIVE
            join profile in db.TenantProfiles.AsNoTracking()on tenant.TenantId equals profile.TenantId
            join branding in db.TenantBranding.AsNoTracking()on tenant.TenantId equals branding.TenantId into colors
            from branding in colors.DefaultIfEmpty()select new AssociationColorsResponse(tenant.TenantId, branding == null ? null : branding.PrimaryColor, branding == null ? null : branding.SecondaryColor, profile.DisplayName, tenant.Subdomain, branding != null && branding.LogoObjectKey != null && branding.LogoChecksum != null ? "/platform-tenant/api/tenants/" + tenant.TenantId + "/branding/logo/view?v=" + branding.LogoChecksum : null);
        return await query.SingleOrDefaultAsync(ct);
    }

    public Task<bool> TenantExistsAsync(Guid id, CancellationToken ct) => db.Tenants.AnyAsync(t => t.TenantId == id, ct);
}
