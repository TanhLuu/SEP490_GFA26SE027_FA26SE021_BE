using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetTenantMembership;
public sealed class GetTenantMembershipQueryHandler(MembershipDisplayReaderActions display, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<GetTenantMembershipQuery, MembershipSummary>
{
    public async Task<MembershipSummary> Handle(GetTenantMembershipQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var id = request.MembershipId;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        return await display.MemberAsync(await store.FindAsync<Membership>(x => x.MembershipId == id && x.TenantId == tenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND"), ct);
    }
}
