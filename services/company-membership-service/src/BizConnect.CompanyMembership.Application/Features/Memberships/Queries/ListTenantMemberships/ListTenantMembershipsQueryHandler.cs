using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.ListTenantMemberships;
public sealed class ListTenantMembershipsQueryHandler(MembershipDisplayReaderActions display, IBusinessActor actor, ICompanyQueryStore queries) : IRequestHandler<ListTenantMembershipsQuery, MembershipPage<MembershipSummary>>
{
    public async Task<MembershipPage<MembershipSummary>> Handle(ListTenantMembershipsQuery request, CancellationToken cancellationToken)
    {
        var tenant = request.TenantId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenant, ct);
        Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        // EndsBefore: members whose current term ends by then (the overview counts those due to renew).
        var endsBefore = request.EndsBefore;
        return await display.MembersAsync(await queries.PageAsync<Membership>(x => x.TenantId == tenant && (status == null || x.Status == status) && (endsBefore == null || x.EndsAt != null && x.EndsAt <= endsBefore), x => x.MembershipId, page, size, ct), ct);
    }
}
