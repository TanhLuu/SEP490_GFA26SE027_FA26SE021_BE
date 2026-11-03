using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListTenantApplications;
public sealed class ListTenantApplicationsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<ListTenantApplicationsQuery, MembershipPage<MembershipApplication>>
{
    public async Task<MembershipPage<MembershipApplication>> Handle(ListTenantApplicationsQuery request, CancellationToken cancellationToken)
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
        return await memberships.ApplicationsAsync(tenantId, status, search, page, size, ct);
    }
}
