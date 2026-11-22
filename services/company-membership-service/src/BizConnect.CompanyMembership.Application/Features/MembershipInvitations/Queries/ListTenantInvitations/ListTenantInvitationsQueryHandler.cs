using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipInvitations;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;
public sealed class ListTenantInvitationsQueryHandler(MembershipDisplayReaderActions display, MembershipInvitationActions actions, IBusinessActor actor, TimeProvider clock, IMembershipStore memberships) : IRequestHandler<ListTenantInvitationsQuery, MembershipPage<MembershipInvitationView>>
{
    public async Task<MembershipPage<MembershipInvitationView>> Handle(ListTenantInvitationsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        MembershipInvitationActions.Page(status, page, size);
        return await display.InvitationsAsync(actions.Views(await memberships.InvitationsAsync(tenantId, null, status, page, size, clock.GetUtcNow(), ct)), ct);
    }
}
