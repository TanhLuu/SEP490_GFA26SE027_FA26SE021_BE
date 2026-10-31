using BizConnect.PlatformTenant.Application.Abstractions;
using BizConnect.PlatformTenant.Application.AssociationRegistrations;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Domain.Enums;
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
        var activation = await AssociationRegistrationRepository.ReadActivationStatesAsync(db, accountId,
            rows.Select(r => r.AssociationRegistrationId).ToArray(), ct);
        var items = rows.Select(r => new AssociationRegistrationListItemResponse(r.AssociationRegistrationId,
            r.SubmittedByAccountId, r.LegalName, r.ShortName, r.Status,
            r.RequestedPlanVersion is not { } v ? null : new RequestedPlanVersionResponse(v.PlanVersionId, v.PlanId,
                v.Plan.Code, v.Plan.Name, v.VersionNo, v.PriceAmount, v.BillingPeriod, v.EffectiveFrom, v.EffectiveTo),
            r.CreatedAt, r.UpdatedAt, r.Version,
            activation.GetValueOrDefault(r.AssociationRegistrationId))).ToArray();
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<PagedResponse<SupportRequestListItemResponse>> GetSupportRequestsAsync(Guid? tenantId, int page, int pageSize, CancellationToken ct, SupportRequestFilter? filter = null)
    {
        Validate(page, pageSize);
        if (tenantId.HasValue && !await db.Tenants.AnyAsync(t => t.TenantId == tenantId, ct)) throw new NotFoundException("Tenant was not found.");
        var query = db.SupportRequests.AsNoTracking().Where(r => r.RecipientTenantId == null);
        if (tenantId.HasValue) query = query.Where(r => r.TenantId == tenantId);
        if (filter is not null)
        {
            if (filter.Status is { } status)
            {
                if (!Enum.IsDefined(status)) throw new ApplicationValidationException("Invalid support status.");
                query = query.Where(r => r.Status == status);
            }
            if (filter.Channel is { } channel)
            {
                if (channel is not (SupportChannel.AA_TO_SA or SupportChannel.BUSINESS_TO_SA))
                    throw new ApplicationValidationException("This channel belongs to association support.");
                query = channel == SupportChannel.AA_TO_SA ? query.Where(r => r.TenantId != null) : query.Where(r => r.RequesterCompanyId != null);
            }
            var term = filter.Search?.Trim();
            if (term is { Length: > 200 }) throw new ApplicationValidationException("Search must be at most 200 characters.");
            if (!string.IsNullOrEmpty(term)) query = query.Where(r => r.Subject.ToLower().Contains(term.ToLower()));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.SupportRequestId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new SupportRequestListItemResponse(r.SupportRequestId, r.TenantId, r.Subject, r.Status, r.CreatedAt, r.ResolvedAt, r.RequesterCompanyId, r.RecipientTenantId, db.TenantProfiles.Where(p => p.TenantId == r.RecipientTenantId).Select(p => p.DisplayName).FirstOrDefault())).ToArrayAsync(ct);
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<PagedResponse<SupportRequestListItemResponse>> GetCompanySupportRequestsAsync(Guid companyId, int page, int pageSize, CancellationToken ct)
    {
        Validate(page, pageSize);
        var query = db.SupportRequests.AsNoTracking().Where(r => r.RequesterCompanyId == companyId);
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(r => r.CreatedAt).ThenBy(r => r.SupportRequestId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(r => new SupportRequestListItemResponse(r.SupportRequestId, r.TenantId, r.Subject, r.Status, r.CreatedAt, r.ResolvedAt, r.RequesterCompanyId, r.RecipientTenantId, db.TenantProfiles.Where(p => p.TenantId == r.RecipientTenantId).Select(p => p.DisplayName).FirstOrDefault())).ToArrayAsync(ct);
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    // Only ACTIVE tenants are operational associations; pending/provisioning/closing/closed stay hidden.
    // Exposes the public display identity only (no contacts, registration or subscription data).
    public async Task<PagedResponse<AssociationDirectoryItemResponse>> GetAssociationDirectoryAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        Validate(page, pageSize);
        var term = search?.Trim();
        if (term is { Length: > 200 }) throw new ApplicationValidationException("Search must be at most 200 characters.");
        var query = from t in db.Tenants.AsNoTracking()
                    join p in db.TenantProfiles.AsNoTracking() on t.TenantId equals p.TenantId
                    where t.Status == TenantStatus.ACTIVE
                    select new { t.TenantId, p.DisplayName, p.ShortName,
                        LegalVerifiedAt = db.AssociationVerifications.Where(v => v.TenantId == t.TenantId
                            && v.Status == BizConnect.PlatformTenant.Domain.Enums.AssociationVerificationStatus.APPROVED)
                            .Max(v => v.DecidedAt) };
        if (!string.IsNullOrEmpty(term))
        {
            var lowered = term.ToLowerInvariant();
            query = query.Where(x => x.DisplayName.ToLower().Contains(lowered) ||
                (x.ShortName != null && x.ShortName.ToLower().Contains(lowered)));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(x => x.DisplayName).ThenBy(x => x.TenantId).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new AssociationDirectoryItemResponse(x.TenantId, x.DisplayName, x.ShortName, x.LegalVerifiedAt)).ToArrayAsync(ct);
        return new(items, page, pageSize, total, (int)Math.Ceiling(total / (double)pageSize));
    }

    public async Task<AssociationColorsResponse> GetAssociationColorsAsync(Guid tenantId, CancellationToken ct)
    {
        // Like the directory, only expose visual identity for ACTIVE associations.
        // This does not grant workspace or membership authorization.
        var query = from tenant in db.Tenants.AsNoTracking()
                    where tenant.TenantId == tenantId && tenant.Status == TenantStatus.ACTIVE
                    join profile in db.TenantProfiles.AsNoTracking() on tenant.TenantId equals profile.TenantId
                    join branding in db.TenantBranding.AsNoTracking() on tenant.TenantId equals branding.TenantId into colors
                    from branding in colors.DefaultIfEmpty()
                    select new AssociationColorsResponse(tenant.TenantId,
                        branding == null ? null : branding.PrimaryColor,
                        branding == null ? null : branding.SecondaryColor, profile.DisplayName, tenant.Subdomain,
                        branding != null && branding.LogoObjectKey != null && branding.LogoChecksum != null
                            ? "/platform-tenant/api/tenants/" + tenant.TenantId + "/branding/logo/view?v=" + branding.LogoChecksum : null);
        return await query.SingleOrDefaultAsync(ct)
            ?? throw new NotFoundException("Active association was not found.");
    }

    private static void Validate(int page, int pageSize)
    {
        if (page < 1 || pageSize is < 1 or > 100) throw new ApplicationValidationException("Page >= 1 and pageSize between 1 and 100 are required.");
    }
}
