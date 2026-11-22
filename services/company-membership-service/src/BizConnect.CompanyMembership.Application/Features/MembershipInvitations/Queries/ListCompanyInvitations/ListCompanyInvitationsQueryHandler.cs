using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;
public sealed class ListCompanyInvitationsQueryHandler(MembershipDisplayReaderActions display, MembershipInvitationActions actions, IBusinessActor actor, TimeProvider clock, IMembershipStore memberships) : IRequestHandler<ListCompanyInvitationsQuery, MembershipPage<MembershipInvitationView>>
{
    public async Task<MembershipPage<MembershipInvitationView>> Handle(ListCompanyInvitationsQuery request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.OwnerAsync(companyId, ct);
        MembershipInvitationActions.Page(status, page, size);
        return await display.InvitationsAsync(actions.Views(await memberships.InvitationsAsync(null, companyId, status, page, size, clock.GetUtcNow(), ct)), ct);
    }
}
