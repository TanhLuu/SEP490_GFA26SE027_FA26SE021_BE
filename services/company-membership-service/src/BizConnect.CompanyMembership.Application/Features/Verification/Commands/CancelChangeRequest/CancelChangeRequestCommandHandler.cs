using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;
public sealed class CancelChangeRequestCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<CancelChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(CancelChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var(item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            // Only the owner's own request can be withdrawn by the owner, at any time before the platform decides;
            // a reverification is the platform's.
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && CompanyVerificationRules.IsOpen(item.Status), 409, "INVALID_VERIFICATION_TRANSITION");
            Move(item, VerificationCaseStatus.CANCELLED, null, clock.GetUtcNow());
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }
}
