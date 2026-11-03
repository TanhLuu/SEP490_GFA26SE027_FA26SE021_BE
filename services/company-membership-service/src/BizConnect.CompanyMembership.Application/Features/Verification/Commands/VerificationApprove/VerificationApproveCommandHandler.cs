using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationApprove;
public sealed class VerificationApproveCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<VerificationApproveCommand, VerificationCaseView>
{
    public Task<VerificationCaseView> Handle(VerificationApproveCommand request, CancellationToken ct)
    {
        var caseId = request.caseId;
        var input = request.input;
        return DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Status is VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, 409, "INVALID_VERIFICATION_TRANSITION");
            var note = string.IsNullOrWhiteSpace(input.Reason) ? null : Text(input.Reason, 1, 2000, "VERIFICATION_REASON_INVALID");
            if (item.Kind == VerificationCaseKind.CHANGE_REQUEST)
            {
                Rules.Require(company.Status is CompanyStatus.ACTIVE or CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_STATE");
                ValidateMerged(item, company);
                if (item.ProposedTaxId is not null)
                    Rules.Require(!await registrationStore.TaxIdInUseAsync(item.ProposedTaxId, company.CompanyId, ct), 409, "COMPANY_TAX_ID_IN_USE");
                ApplyApproved(item, company, now);
            }
            else if (item.SuspendedByCase && company.Status == CompanyStatus.SUSPENDED)
                await suspensions.Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestoreLoaded.CompanyRestoreLoadedCommand(company, "Hồ sơ xác minh lại đã được chấp nhận."), ct);
            Move(item, VerificationCaseStatus.APPROVED, note, now);
            item.DecisionReason = note;
            store.Add(MembershipNotifications.Verification(item, "APPROVED", now));
        }, ct);
    }
}
