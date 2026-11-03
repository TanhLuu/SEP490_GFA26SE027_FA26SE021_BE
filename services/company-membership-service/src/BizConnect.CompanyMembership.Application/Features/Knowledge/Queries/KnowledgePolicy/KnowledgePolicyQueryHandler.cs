using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Knowledge;
namespace BizConnect.CompanyMembership.Application.Features.Knowledge.Queries.KnowledgePolicy;
public sealed class KnowledgePolicyQueryHandler(AssociationKnowledgeActions associationKnowledgeActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<KnowledgePolicyQuery, AiPolicyView>
{
    public async Task<AiPolicyView> Handle(KnowledgePolicyQuery request, CancellationToken ct)
    {
        var tenant = request.tenant;
        var company = request.company;
        if (company is { } id)
        {
            await actor.OwnerAsync(id, ct);
            var now = clock.GetUtcNow();
            Rules.Require(await store.FindAsync<Membership>(x => x.CompanyId == id && x.TenantId == tenant && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now) && (x.EndsAt == null || x.EndsAt > now), ct)is not null, 403, "MEMBERSHIP_NOT_ACTIVE");
        }
        else
            await actor.AssociationAsync(tenant, ct);
        return await associationKnowledgeActions.KnowledgeResolvePolicyAsync(tenant, ct);
    }
}
