using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Queries.GetVerificationCase;
public sealed class GetVerificationCaseQueryHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<GetVerificationCaseQuery, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(GetVerificationCaseQuery request, CancellationToken ct)
    {
        var caseId = request.CaseId;
        await actor.SuperAdminAsync(ct);
        var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == caseId, ct) ?? throw new BusinessException(404, "VERIFICATION_CASE_NOT_FOUND");
        return await ViewAsync(item, await CompanyAsync(item.CompanyId, ct), ct);
    }
}
