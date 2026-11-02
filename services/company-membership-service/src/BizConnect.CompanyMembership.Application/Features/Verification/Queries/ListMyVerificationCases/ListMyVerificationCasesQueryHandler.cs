using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;
public sealed class ListMyVerificationCasesQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<ListMyVerificationCasesQuery, IReadOnlyList<VerificationCaseView>>
{
    public async Task<IReadOnlyList<VerificationCaseView>> Handle(ListMyVerificationCasesQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        await actor.OwnerAsync(companyId, ct);
        var company = await CompanyAsync(companyId, ct);
        var cases = (await store.ListAsync<CompanyVerificationCase>(x => x.CompanyId == companyId, ct)).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.CaseId).Take(50).ToArray();
        var views = new List<VerificationCaseView>(cases.Length);
        foreach (var item in cases)
            views.Add(await ViewAsync(item, company, ct));
        return views;
    }
}
