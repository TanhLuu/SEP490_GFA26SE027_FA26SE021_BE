using BizConnect.CompanyMembership.Domain.Entities;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase;
public sealed class GetVerificationCaseQueryHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor) : IRequestHandler<GetVerificationCaseQuery, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(GetVerificationCaseQuery request, CancellationToken ct)
    {
        var caseId = request.CaseId;
        await actor.SuperAdminAsync(ct);
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        return await actions.ViewAsync(item, await actions.CompanyAsync(item.CompanyId, ct), ct, includeRemoved: true);
    }
}
