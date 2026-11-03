using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase;
public sealed class GetMyVerificationCaseQueryHandler(CompanyVerificationActions actions, IBusinessActor actor) : IRequestHandler<GetMyVerificationCaseQuery, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(GetMyVerificationCaseQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        await actor.OwnerAsync(companyId, ct);
        var(item, company) = await actions.LoadOwnedAsync(companyId, caseId, null, ct, write: false);
        return await actions.ViewAsync(item, company, ct);
    }
}
