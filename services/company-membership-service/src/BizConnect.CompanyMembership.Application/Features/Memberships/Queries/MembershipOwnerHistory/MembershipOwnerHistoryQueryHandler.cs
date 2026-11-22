using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
namespace BizConnect.CompanyMembership.Application.Features.Memberships.Queries.MembershipOwnerHistory;
public sealed class MembershipOwnerHistoryQueryHandler(MembershipDisplayReaderActions display, IBusinessActor actor, ICompanyDataStore store) : IRequestHandler<MembershipOwnerHistoryQuery, IReadOnlyList<MembershipHistoryView>>
{
    public async Task<IReadOnlyList<MembershipHistoryView>> Handle(MembershipOwnerHistoryQuery request, CancellationToken ct)
    {
        var r = await HandleCoreAsync(request, ct);
        return r.Select(MembershipHistoryView.From).ToArray();
    }

    private async Task<IReadOnlyList<MembershipHistory>> HandleCoreAsync(MembershipOwnerHistoryQuery request, CancellationToken ct)
    {
        var company = request.company;
        var id = request.id;
        await display.OwnedAsync(actor, company, id, ct);
        return (await store.ListAsync<MembershipHistory>(x => x.MembershipId == id, ct)).OrderBy(x => x.OccurredAt).ThenBy(x => x.HistoryId).ToArray();
    }
}
