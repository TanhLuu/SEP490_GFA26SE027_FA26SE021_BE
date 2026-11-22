using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Memberships;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.GetMembershipHistory;
public sealed class GetMembershipHistoryQueryHandler(MembershipLifecycleActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<GetMembershipHistoryQuery, IReadOnlyList<MembershipHistoryView>>
{
    public async Task<IReadOnlyList<MembershipHistoryView>> Handle(GetMembershipHistoryQuery request, CancellationToken cancellationToken)
    {
        var r = await HandleCoreAsync(request, cancellationToken);
        return r.Select(MembershipHistoryView.From).ToArray();
    }

    private async Task<IReadOnlyList<MembershipHistory>> HandleCoreAsync(GetMembershipHistoryQuery request, CancellationToken cancellationToken)
    {
        var tenant = request.TenantId;
        var id = request.MembershipId;
        var ct = cancellationToken;
        await actor.AssociationAsync(tenant, ct);
        await actions.FindAsync(tenant, id, ct);
        return (await store.ListAsync<MembershipHistory>(x => x.MembershipId == id, ct)).OrderBy(x => x.OccurredAt).ThenBy(x => x.HistoryId).ToArray();
    }
}
