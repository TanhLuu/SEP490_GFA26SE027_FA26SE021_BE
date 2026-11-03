using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;
public sealed class RequestVerificationInfoCommandHandler(ICompanyDataStore store, IBusinessActor actor, TimeProvider clock, IDocumentStorage storage, MediatR.ISender suspensions, ICompanyQueryStore queries, IRegistrationStore registrationStore, IVerificationStore verificationStore, MediatR.ISender mediator) : CompanyVerificationContext(store, actor, clock, storage, suspensions, queries, registrationStore, verificationStore, mediator), IRequestHandler<RequestVerificationInfoCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(RequestVerificationInfoCommand request, CancellationToken ct)
    {
        var caseId = request.CaseId;
        var input = request.Input;
        var reason = Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
        Rules.Require(input.DueDays is null or (>= 1 and <= 90), 400, "VERIFICATION_DUE_DAYS_INVALID");
        return await DecideAsync(caseId, input.Version, async (item, _, now) =>
        {
            Rules.Require(item.Status is VerificationCaseStatus.SUBMITTED or VerificationCaseStatus.UNDER_REVIEW, 409, "INVALID_VERIFICATION_TRANSITION");
            var types = input.DocumentTypes is { Length: > 0 } ? await DocumentTypesAsync(input.DocumentTypes, ct) : null;
            Move(item, VerificationCaseStatus.AWAITING_OWNER, reason, now);
            item.DecisionReason = reason;
            if (item.Kind == VerificationCaseKind.REVERIFICATION)
            {
                if (types is not null)
                    item.RequestedDocumentTypes = types;
                item.DueAt = now.AddDays(input.DueDays ?? CompanyVerificationRules.DefaultDueDays);
            }

            store.Add(MembershipNotifications.Verification(item, "MORE_INFO", now));
        }, ct);
    }
}
