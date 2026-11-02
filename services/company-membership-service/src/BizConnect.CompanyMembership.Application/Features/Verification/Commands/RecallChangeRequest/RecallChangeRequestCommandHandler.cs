using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.RecallChangeRequest;
public sealed class RecallChangeRequestCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<RecallChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(RecallChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var(item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && CompanyVerificationRules.AwaitingReview.Contains(item.Status), 409, "INVALID_VERIFICATION_TRANSITION");
            Move(item, VerificationCaseStatus.AWAITING_OWNER, null, clock.GetUtcNow());
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }
}
