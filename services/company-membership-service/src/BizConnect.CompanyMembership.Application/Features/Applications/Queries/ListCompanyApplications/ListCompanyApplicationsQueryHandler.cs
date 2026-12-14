using BizConnect.CompanyMembership.Domain.Rules;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Applications.Queries.ListCompanyApplications;
public sealed class ListCompanyApplicationsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<ListCompanyApplicationsQuery, MembershipPage<MembershipApplicationSummary>>
{
    public async Task<MembershipPage<MembershipApplicationSummary>> Handle(ListCompanyApplicationsQuery request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return new(r.Items.Select(x => new MembershipApplicationSummary(x, null)).ToArray(), r.Page, r.PageSize, r.Total);
    }

    private async Task<MembershipPage<MembershipApplication>> HandleCoreAsync(ListCompanyApplicationsQuery request, CancellationToken cancellationToken)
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
        // Statuses are filtered after the review deadline is applied, so EXPIRED includes requests that just ran out.
        var now = clock.GetUtcNow();
        var all = (await store.ListAsync<MembershipApplication>(x => x.CompanyId == companyId, ct)).Select(x => MembershipApplicationRules.Settle(x, now)).Where(x => status == null || x.Status == status).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.ApplicationId).ToArray();
        return new(all.Skip((page - 1) * size).Take(size).ToArray(), page, size, all.Length);
    }
}
