using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;
public sealed class UpdateChangeRequestCommandHandler(CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<UpdateChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(UpdateChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var(item, company) = await actions.LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "VERIFICATION_CASE_NOT_EDITABLE");
            await actions.ProposeAsync(item, company, input, ct);
            item.UpdatedAt = clock.GetUtcNow();
            store.Touch(item);
            await store.SaveAsync(ct);
            return await actions.ViewAsync(item, company, ct);
        }, ct);
    }
}
