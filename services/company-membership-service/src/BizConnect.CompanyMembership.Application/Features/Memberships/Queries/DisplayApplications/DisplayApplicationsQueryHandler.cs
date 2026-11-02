using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayApplications;
public sealed class DisplayApplicationsQueryHandler(ICompanyDataStore store, MediatR.ISender mediator, TimeProvider? clock = null) : MembershipDisplayReaderContext(store, mediator, clock), IRequestHandler<DisplayApplicationsQuery, MembershipPage<MembershipApplicationSummary>>
{
    public async Task<MembershipPage<MembershipApplicationSummary>> Handle(DisplayApplicationsQuery request, CancellationToken ct)
    {
        var page = request.page;
        var names = await NamesAsync(page.Items.Select(x => x.CompanyId).Distinct().ToArray(), [], ct);
        return new(page.Items.Select(x => new MembershipApplicationSummary(x, names.Companies.GetValueOrDefault(x.CompanyId))).ToArray(), page.Page, page.PageSize, page.Total);
    }
}
