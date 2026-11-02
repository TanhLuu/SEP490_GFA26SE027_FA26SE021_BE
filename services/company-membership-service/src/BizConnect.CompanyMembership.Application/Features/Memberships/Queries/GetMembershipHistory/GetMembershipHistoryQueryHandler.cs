using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
public sealed class GetMembershipHistoryQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<GetMembershipHistoryQuery, IReadOnlyList<MembershipHistory>>
{
    public async Task<IReadOnlyList<MembershipHistory>> Handle(GetMembershipHistoryQuery request, CancellationToken cancellationToken)
    {
        var tenant = request.TenantId;
        var id = request.MembershipId;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenant, ct);
        await FindAsync(tenant, id, ct);
        return (await store.ListAsync<MembershipHistory>(x => x.MembershipId == id, ct)).OrderBy(x => x.OccurredAt).ThenBy(x => x.HistoryId).ToArray();
    }
}
