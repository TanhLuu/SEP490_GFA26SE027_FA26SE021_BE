using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
public sealed class ListTenantApplicationsQueryHandler(MembershipDisplayReaderActions display, IBusinessActor actor, IMembershipStore memberships) : IRequestHandler<ListTenantApplicationsQuery, MembershipPage<MembershipApplicationSummary>>
{
    public async Task<MembershipPage<MembershipApplicationSummary>> Handle(ListTenantApplicationsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var status = request.Status;
        var search = request.Search;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        Rules.Require(search is null || search.Length <= 255, 400, "INVALID_SEARCH");
        return await display.ApplicationsAsync(await memberships.ApplicationsAsync(tenantId, status, search, page, size, ct), ct);
    }
}
