using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.DisplayInvitations;
public sealed class DisplayInvitationsQueryHandler(ICompanyDataStore store, MediatR.ISender mediator, TimeProvider? clock = null) : MembershipDisplayReaderContext(store, mediator, clock), IRequestHandler<DisplayInvitationsQuery, MembershipPage<MembershipInvitationView>>
{
    public async Task<MembershipPage<MembershipInvitationView>> Handle(DisplayInvitationsQuery request, CancellationToken ct)
    {
        var page = request.page;
        var names = await NamesAsync(page.Items.Select(x => x.Invitation.CompanyId).Distinct().ToArray(), [], ct);
        return new(page.Items.Select(x => x with { CompanyName = names.Companies.GetValueOrDefault(x.Invitation.CompanyId) }).ToArray(), page.Page, page.PageSize, page.Total);
    }
}
