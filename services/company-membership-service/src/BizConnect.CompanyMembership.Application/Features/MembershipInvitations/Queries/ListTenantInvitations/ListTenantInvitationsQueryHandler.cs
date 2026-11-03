using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListTenantInvitations;
public sealed class ListTenantInvitationsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipInvitationContext(store, actor, clock, applications, owners, delivery, queries, memberships, mediator), IRequestHandler<ListTenantInvitationsQuery, MembershipPage<MembershipInvitationView>>
{
    public async Task<MembershipPage<MembershipInvitationView>> Handle(ListTenantInvitationsQuery request, CancellationToken cancellationToken)
    {
        var tenantId = request.TenantId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenantId, ct);
        Page(status, page, size);
        return Views(await memberships.InvitationsAsync(tenantId, null, status, page, size, clock.GetUtcNow(), ct));
    }
}
