using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListProfileChanges;
public sealed class ListProfileChangesQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<ListProfileChangesQuery, IReadOnlyList<ProfileChangeView>>
{
    public async Task<IReadOnlyList<ProfileChangeView>> Handle(ListProfileChangesQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var admin = request.Admin;
        if (admin)
            await actor.SuperAdminAsync(ct);
        else
            await actor.OwnerAsync(companyId, ct);
        await CompanyAsync(companyId, ct);
        return (await store.ListAsync<CompanyProfileChange>(x => x.CompanyId == companyId, ct)).OrderByDescending(x => x.ChangedAt).ThenBy(x => x.ChangeId).Take(200).Select(x => new ProfileChangeView(x.ChangeId, x.Field, x.OldValue, x.NewValue, x.Source, x.CaseId, x.ChangedAt)).ToArray();
    }
}
