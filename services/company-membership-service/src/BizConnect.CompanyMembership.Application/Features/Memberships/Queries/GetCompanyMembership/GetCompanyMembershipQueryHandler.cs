using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetCompanyMembership;
public sealed class GetCompanyMembershipQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<GetCompanyMembershipQuery, Membership>
{
    public async Task<Membership> Handle(GetCompanyMembershipQuery request, CancellationToken cancellationToken)
    {
        var company = request.CompanyId;
        var id = request.MembershipId;
        var ct = cancellationToken;
        await actor.OwnerAsync(company, ct);
        return await store.FindAsync<Membership>(x => x.CompanyId == company && x.MembershipId == id, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
}
