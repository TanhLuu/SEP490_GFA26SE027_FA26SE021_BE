using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetMyVerificationCase;
public sealed class GetMyVerificationCaseQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<GetMyVerificationCaseQuery, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(GetMyVerificationCaseQuery request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        await actor.OwnerAsync(companyId, ct);
        var(item, company) = await LoadOwnedAsync(companyId, caseId, null, ct, write: false);
        return await ViewAsync(item, company, ct);
    }
}
