using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;
public sealed class MembershipOwnerHistoryQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<MembershipOwnerHistoryQuery, IReadOnlyList<MembershipHistory>>
{
    public async Task<IReadOnlyList<MembershipHistory>> Handle(MembershipOwnerHistoryQuery request, CancellationToken ct)
    {
        var company = request.company;
        var id = request.id;
        await mediator.Send(new BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership.GetCompanyMembershipQuery(company, id), ct);
        return (await store.ListAsync<MembershipHistory>(x => x.MembershipId == id, ct)).OrderBy(x => x.OccurredAt).ThenBy(x => x.HistoryId).ToArray();
    }
}
