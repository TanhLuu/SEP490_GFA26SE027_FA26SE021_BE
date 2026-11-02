using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
public sealed class ListTenantMembershipsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, MediatR.ISender deferred, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipLifecycleContext(store, actor, clock, quota, deferred, queries, memberships, mediator), IRequestHandler<ListTenantMembershipsQuery, MembershipPage<Membership>>
{
    public async Task<MembershipPage<Membership>> Handle(ListTenantMembershipsQuery request, CancellationToken cancellationToken)
    {
        var tenant = request.TenantId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenant, ct);
        Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        return await queries.PageAsync<Membership>(x => x.TenantId == tenant && (status == null || x.Status == status), x => x.MembershipId, page, size, ct);
    }
}
