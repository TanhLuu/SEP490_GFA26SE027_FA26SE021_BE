using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListCompanyMemberships;
public sealed class ListCompanyMembershipsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<ListCompanyMembershipsQuery, MembershipPage<Membership>>
{
    public async Task<MembershipPage<Membership>> Handle(ListCompanyMembershipsQuery request, CancellationToken cancellationToken)
    {
        var company = request.CompanyId;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.OwnerAsync(company, ct);
        return await queries.PageAsync<Membership>(x => x.CompanyId == company, x => x.MembershipId, page, size, ct);
    }
}
