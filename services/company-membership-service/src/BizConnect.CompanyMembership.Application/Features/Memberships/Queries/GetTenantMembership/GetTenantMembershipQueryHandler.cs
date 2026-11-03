using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
public sealed class GetTenantMembershipQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender quota, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApprovalContext(store, actor, clock, quota, memberships, mediator), IRequestHandler<GetTenantMembershipQuery, Membership>
{
    public async Task<Membership> Handle(GetTenantMembershipQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.MembershipId;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        return await store.FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
    }
}
