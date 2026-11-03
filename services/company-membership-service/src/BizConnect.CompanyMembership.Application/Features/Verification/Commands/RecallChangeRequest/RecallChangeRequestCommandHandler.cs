using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.RecallChangeRequest;
public sealed class RecallChangeRequestCommandHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<RecallChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(RecallChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var(item, company) = await actions.LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && CompanyVerificationRules.AwaitingReview.Contains(item.Status), 409, "INVALID_VERIFICATION_TRANSITION");
            actions.Move(item, VerificationCaseStatus.AWAITING_OWNER, null, clock.GetUtcNow());
            await store.SaveAsync(ct);
            return await actions.ViewAsync(item, company, ct);
        }, ct);
    }
}
