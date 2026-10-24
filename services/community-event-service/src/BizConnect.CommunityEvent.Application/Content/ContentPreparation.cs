using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Application.Security;
using BizConnect.CommunityEvent.Domain.Content;

namespace BizConnect.CommunityEvent.Application.Content;

// Trusted consumer context; use cases live in handlers.
public sealed class ContentPreparation(ICurrentActor actor, IContentMembershipBoundary membership)
{
    public Guid ConsumerAccount()
    {
        if (!actor.IsAuthenticated || actor.AccountId is not Guid id) throw new UnauthenticatedException();
        return id;
    }

    public async Task<ContentReaderContext> Reader(Guid tenantId, Guid accountId, CancellationToken ct)
    {
        var context = await membership.ResolveReaderAsync(tenantId, accountId, actor.CompanyId, ct);
        if (context is null || context.TenantId != tenantId || context.AccountId != accountId ||
            context.CompanyId != actor.CompanyId || context.MembershipPackageIds is null ||
            context.MembershipPackageIds.Count > 1000)
            throw new ExternalDependencyUnavailableException();
        return context;
    }
}
