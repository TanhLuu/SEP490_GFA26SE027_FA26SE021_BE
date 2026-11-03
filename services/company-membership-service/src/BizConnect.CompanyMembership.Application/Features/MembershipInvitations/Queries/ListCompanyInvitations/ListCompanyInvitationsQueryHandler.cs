using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipInvitations.Queries.ListCompanyInvitations;
public sealed class ListCompanyInvitationsQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, MediatR.ISender applications, ICompanyOwnerLookup owners, IMembershipInvitationDelivery delivery, ICompanyQueryStore queries, IMembershipStore memberships, MediatR.ISender mediator) : MembershipInvitationContext(store, actor, clock, applications, owners, delivery, queries, memberships, mediator), IRequestHandler<ListCompanyInvitationsQuery, MembershipPage<MembershipInvitationView>>
{
    public async Task<MembershipPage<MembershipInvitationView>> Handle(ListCompanyInvitationsQuery request, CancellationToken cancellationToken)
    {
        var companyId = request.CompanyId;
        var status = request.Status;
        var page = request.PageNumber;
        var size = request.PageSize;
        var ct = cancellationToken;
        await actor.OwnerAsync(companyId, ct);
        Page(status, page, size);
        return Views(await memberships.InvitationsAsync(null, companyId, status, page, size, clock.GetUtcNow(), ct));
    }
}
