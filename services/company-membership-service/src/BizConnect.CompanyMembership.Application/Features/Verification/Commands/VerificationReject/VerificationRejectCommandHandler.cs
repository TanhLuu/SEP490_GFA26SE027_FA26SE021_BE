using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.VerificationReject;
public sealed class VerificationRejectCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<VerificationRejectCommand, VerificationCaseView>
{
    public Task<VerificationCaseView> Handle(VerificationRejectCommand request, CancellationToken ct)
    {
        var caseId = request.caseId;
        var input = request.input;
        return DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Status is VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, 409, "INVALID_VERIFICATION_TRANSITION");
            var reason = Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
            if (item.Kind == VerificationCaseKind.REVERIFICATION && input.Suspend && company.Status == CompanyStatus.ACTIVE)
                await suspensions.Send(new BizConnect.CompanyMembership.Application.Features.Companies.Commands.CompanySuspendLoaded.CompanySuspendLoadedCommand(company, Clip("Hồ sơ xác minh lại không được chấp nhận: " + reason)), default);
            Move(item, VerificationCaseStatus.REJECTED, reason, now);
            item.DecisionReason = reason;
            store.Add(MembershipNotifications.Verification(item, "REJECTED", now));
        }, ct);
    }
}
