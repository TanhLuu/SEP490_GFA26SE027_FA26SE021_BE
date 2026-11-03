using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
public sealed class ListCompanyApplicationsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, ITargetTenantValidation tenantValidation, IDocumentStorage storage, IMembershipStore memberships, MediatR.ISender mediator) : MembershipApplicationContext(store, actor, clock, tenantValidation, storage, memberships, mediator), IRequestHandler<ListCompanyApplicationsQuery, MembershipPage<MembershipApplication>>
{
    public async Task<MembershipPage<MembershipApplication>> Handle(ListCompanyApplicationsQuery request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.OwnerAsync(companyId, ct);
        Rules.Page(page, size);
        Rules.Require(status is null || Enum.IsDefined(status.Value), 400, "INVALID_STATUS");
        // A company applies to a handful of associations; ordering in memory keeps newest-first paging simple.
        var all = (await store.ListAsync<MembershipApplication>(x => x.CompanyId == companyId && (status == null || x.Status == status), ct)).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ApplicationId).ToArray();
        return new(all.Skip((page - 1) * size).Take(size).ToArray(), page, size, all.Length);
    }
}
