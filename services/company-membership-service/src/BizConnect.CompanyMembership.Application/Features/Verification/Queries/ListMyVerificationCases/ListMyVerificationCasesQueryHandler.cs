using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.ListMyVerificationCases;
public sealed class ListMyVerificationCasesQueryHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<ListMyVerificationCasesQuery, IReadOnlyList<VerificationCaseView>>
{
    public async Task<IReadOnlyList<VerificationCaseView>> Handle(ListMyVerificationCasesQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        await actor.OwnerAsync(companyId, ct);
        var company = await actions.CompanyAsync(companyId, ct);
        var cases = (await store.ListAsync<CompanyVerificationCase>(x => x.CompanyId == companyId, ct)).OrderByDescending(x => x.CreatedAt).ThenBy(x => x.CaseId).Take(50).ToArray();
        var views = new List<VerificationCaseView>(cases.Length);
        foreach (var item in cases)
            views.Add(await actions.ViewAsync(item, company, ct));
        return views;
    }
}
