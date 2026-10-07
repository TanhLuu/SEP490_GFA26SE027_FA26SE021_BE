using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Content;

// Shared audience/category validation and trusted consumer context; use cases live in handlers.
public sealed class ContentPreparation(IContentRepository repository, ICurrentActor actor, IContentMembershipBoundary membership)
{
    public Guid ConsumerAccount()
    {
        if (!actor.IsAuthenticated || actor.AccountId is not Guid id) throw new UnauthenticatedException();
        return id;
    }

    public async Task<ContentCategory?> CategoryForArticle(Guid tenantId, Guid? id, CancellationToken ct) =>
        id is null ? null : await repository.FindCategoryAsync(tenantId, id.Value, ct) ?? throw new ArgumentException("Invalid category.");

    public async Task VerifyAudiences(Article article, CancellationToken ct)
    {
        foreach (var audience in article.Audiences)
            if (!await membership.ValidateAudienceAsync(article.TenantId, new(audience.AudienceType, audience.AudienceId), ct))
                throw new ArgumentException("Audience is not valid for this tenant.");
    }

    public async Task<ContentReaderContext> Reader(Guid tenantId, Guid accountId, CancellationToken ct)
    {
        var context = await membership.ResolveReaderAsync(tenantId, accountId, actor.CompanyId, ct);
        if (context is null || context.TenantId != tenantId || context.AccountId != accountId ||
            context.CompanyId != actor.CompanyId || context.MembershipTierIds is null || context.OrganizationUnitIds is null ||
            context.MembershipTierIds.Count > 1000 || context.OrganizationUnitIds.Count > 1000)
            throw new ExternalDependencyUnavailableException();
        return context;
    }
}
