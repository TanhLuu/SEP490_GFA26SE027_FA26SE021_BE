using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges;
public sealed class ListProfileChangesQueryHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<ListProfileChangesQuery, IReadOnlyList<ProfileChangeView>>
{
    public async Task<IReadOnlyList<ProfileChangeView>> Handle(ListProfileChangesQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var admin = request.Admin;
        if (admin)
            await actor.SuperAdminAsync(ct);
        else
            await actor.OwnerAsync(companyId, ct);
        await actions.CompanyAsync(companyId, ct);
        return (await store.ListAsync<CompanyProfileChange>(x => x.CompanyId == companyId, ct)).OrderByDescending(x => x.ChangedAt).ThenBy(x => x.ChangeId).Take(200).Select(x => new ProfileChangeView(x.ChangeId, x.Field, x.OldValue, x.NewValue, x.Source, x.CaseId, x.ChangedAt)).ToArray();
    }
}
