using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.CancelChangeRequest;
public sealed class CancelChangeRequestCommandHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<CancelChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(CancelChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var(item, company) = await actions.LoadOwnedAsync(companyId, caseId, input.Version, ct);
            // Only what the owner opened can be cancelled by the owner, at any time before the platform decides: a change
            // request, or optional documents added on their own. A request of the platform or a Super Admin is not theirs.
            Rules.Require((item.Kind == VerificationCaseKind.CHANGE_REQUEST || await actions.SelfSubmittedAsync(item, ct)) && CompanyVerificationRules.IsOpen(item.Status), 409, "INVALID_VERIFICATION_TRANSITION");
            actions.Move(item, VerificationCaseStatus.CANCELLED, null, clock.GetUtcNow());
            await store.SaveAsync(ct);
            return await actions.ViewAsync(item, company, ct);
        }, ct);
    }
}
