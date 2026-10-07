using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Content;

// Authoritative, per-request context. JWT company/tenant claims alone never prove membership.
// A connector must verify account-to-company association and active membership in this tenant.
public sealed record ContentReaderContext(Guid TenantId, Guid AccountId, Guid? CompanyId,
    bool CompanyUsable, bool ActiveMembership, IReadOnlyList<Guid> MembershipTierIds,
    IReadOnlyList<Guid> OrganizationUnitIds, bool OrganizationUnitsVerified = true)
{
    public static ContentReaderContext AccountOnly(Guid tenantId, Guid accountId) =>
        new(tenantId, accountId, null, false, false, [], []);
}

public interface IContentMembershipBoundary
{
    // ACCOUNT: authorized tenant context; COMPANY: usable company with active tenant membership;
    // MEMBERSHIP_TIER / ORGANIZATION_UNIT: target exists within this tenant.
    // False means invalid. Transport failures/timeouts must become ExternalDependencyUnavailableException.
    Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct);
    async Task<bool> ValidateAudiencesAsync(Guid tenantId, IReadOnlyList<AudienceTarget> targets, CancellationToken ct)
    {
        foreach (var target in targets) if (!await ValidateAudienceAsync(tenantId, target, ct)) return false;
        return true;
    }
    Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct);
}

// Explicitly unavailable, never a permissive fake. Replace only with a real authenticated connector.
public sealed class UnavailableContentMembershipBoundary : IContentMembershipBoundary
{
    public Task<bool> ValidateAudienceAsync(Guid tenantId, AudienceTarget target, CancellationToken ct) =>
        throw new ExternalDependencyUnavailableException();
    public Task<ContentReaderContext> ResolveReaderAsync(Guid tenantId, Guid accountId, Guid? companyId, CancellationToken ct) =>
        throw new ExternalDependencyUnavailableException();
}

public static class ContentReadPolicy
{
    public static bool NeedsVerification(Article article, Guid accountId) =>
        article.Visibility == "MEMBERS_ONLY" ||
        (article.Visibility == "TARGETED" && !article.Audiences.Any(a => a.AudienceType == "ACCOUNT" && a.AudienceId == accountId) &&
         article.Audiences.Any(a => a.AudienceType != "ACCOUNT"));

    public static bool CanRead(Article article, ContentReaderContext reader)
    {
        if (article.TenantId != reader.TenantId || article.Status != "PUBLISHED") return false;
        if (reader.ActiveMembership && !reader.OrganizationUnitsVerified && article.Visibility == "TARGETED"
            && article.Audiences.Any(a => a.AudienceType == "ORGANIZATION_UNIT"))
            throw new ExternalDependencyUnavailableException();
        return article.Visibility switch
        {
            "PUBLIC" => true,
            "MEMBERS_ONLY" => reader.ActiveMembership,
            "TARGETED" => article.Audiences.Any(a => a.AudienceType switch
            {
                "ACCOUNT" => a.AudienceId == reader.AccountId,
                "COMPANY" => reader.CompanyUsable && reader.ActiveMembership && a.AudienceId == reader.CompanyId,
                "MEMBERSHIP_TIER" => reader.ActiveMembership && reader.MembershipTierIds.Contains(a.AudienceId),
                "ORGANIZATION_UNIT" => reader.ActiveMembership && reader.OrganizationUnitIds.Contains(a.AudienceId),
                _ => false
            }),
            _ => false
        };
    }
}
