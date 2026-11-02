using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.UpdateChangeRequest;
public sealed class UpdateChangeRequestCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<UpdateChangeRequestCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(UpdateChangeRequestCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var caseId = request.CaseId;
        var input = request.Input;
        await actor.OwnerAsync(companyId, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var(item, company) = await LoadOwnedAsync(companyId, caseId, input.Version, ct);
            Rules.Require(item.Kind == VerificationCaseKind.CHANGE_REQUEST && item.Status == VerificationCaseStatus.AWAITING_OWNER, 409, "VERIFICATION_CASE_NOT_EDITABLE");
            await ProposeAsync(item, company, input, ct);
            item.UpdatedAt = clock.GetUtcNow();
            store.Touch(item);
            await store.SaveAsync(ct);
            return await ViewAsync(item, company, ct);
        }, ct);
    }
}
