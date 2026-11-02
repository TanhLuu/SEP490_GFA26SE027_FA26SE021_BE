using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationWithdraw;
public sealed class VerificationWithdrawCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<VerificationWithdrawCommand, VerificationCaseView>
{
    public Task<VerificationCaseView> Handle(VerificationWithdrawCommand request, CancellationToken ct)
    {
        var caseId = request.caseId;
        var input = request.input;
        return DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Kind == VerificationCaseKind.REVERIFICATION && CompanyVerificationRules.IsOpen(item.Status), 409, "INVALID_VERIFICATION_TRANSITION");
            var reason = Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
            if (item.SuspendedByCase && company.Status == CompanyStatus.SUSPENDED)
                await suspensions.Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanyRestoreLoaded.CompanyRestoreLoadedCommand(company, "Yêu cầu xác minh lại đã được rút."), ct);
            Move(item, VerificationCaseStatus.CANCELLED, reason, now);
            item.DecisionReason = reason;
            store.Add(MembershipNotifications.Verification(item, "CANCELLED", now));
        }, ct);
    }
}
