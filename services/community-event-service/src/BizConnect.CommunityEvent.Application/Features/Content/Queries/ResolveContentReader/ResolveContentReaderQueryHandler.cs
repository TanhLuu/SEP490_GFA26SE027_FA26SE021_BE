using BizConnect.CommunityEvent.Application.Features.Content;
using BizConnect.CommunityEvent.Application.Common;
using BizConnect.CommunityEvent.Domain.Content;
using BizConnect.CommunityEvent.Domain.Enums;
using MediatR;

namespace BizConnect.CommunityEvent.Application.Features.Content.Queries.ResolveContentReader;
public sealed class ResolveContentReaderQueryHandler(ICurrentActor actor, IContentMembershipBoundary membership) : IRequestHandler<ResolveContentReaderQuery, ContentReaderContext>
{
    public async Task<ContentReaderContext> Handle(ResolveContentReaderQuery request, CancellationToken ct)
    {
        var tenantId = request.TenantId;
        var accountId = request.AccountId;
        var context = await membership.ResolveReaderAsync(tenantId, accountId, actor.CompanyId, ct);
        if (context is null || context.TenantId != tenantId || context.AccountId != accountId || context.CompanyId != actor.CompanyId || context.MembershipPackageIds is null || context.MembershipPackageIds.Count > 1000)
            throw new ExternalDependencyUnavailableException();
        return context;
    }
}
