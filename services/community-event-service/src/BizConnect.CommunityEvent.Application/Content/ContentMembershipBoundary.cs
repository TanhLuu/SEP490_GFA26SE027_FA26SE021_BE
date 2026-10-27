using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Content;

// Authoritative, per-request context. JWT company/tenant claims alone never prove membership.
// A connector must verify account-to-company association and active membership in this tenant.
public sealed record ContentReaderContext(Guid TenantId, Guid AccountId, Guid? CompanyId,
    bool CompanyUsable, bool ActiveMembership, IReadOnlyList<Guid> MembershipPackageIds)
{
    public static ContentReaderContext AccountOnly(Guid tenantId, Guid accountId) =>
        new(tenantId, accountId, null, false, false, []);
}

public interface IContentMembershipBoundary
{
    // Survey MEMBERSHIP_PACKAGE: target exists within this tenant.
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
    public static bool NeedsVerification(Article article) => article.Visibility == ContentVisibility.MEMBERS_ONLY;

    public static bool CanRead(Article article, ContentReaderContext reader)
    {
        if (article.TenantId != reader.TenantId || article.Status != ArticleStatus.PUBLISHED) return false;
        return article.Visibility switch
        {
            ContentVisibility.PUBLIC => true,
            ContentVisibility.MEMBERS_ONLY => reader.ActiveMembership,
            _ => false
        };
    }
}
