using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
using BizConnect.CompanyMembership.Domain.Rules;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.RequestVerificationInfo;
public sealed class RequestVerificationInfoCommandHandler(CompanyVerificationActions actions, ICompanyDataStore store) : IRequestHandler<RequestVerificationInfoCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(RequestVerificationInfoCommand request, CancellationToken ct)
    {
        var caseId = request.CaseId;
        var input = request.Input;
        var reason = CompanyVerificationActions.Text(input.Reason, 5, 2000, "VERIFICATION_REASON_REQUIRED");
        return await actions.DecideAsync(caseId, input.Version, async (item, _, now) =>
        {
            Rules.Require(item.Status == VerificationCaseStatus.SUBMITTED, 409, "INVALID_VERIFICATION_TRANSITION");
            var types = input.DocumentTypes is { Length: > 0 } ? await actions.DocumentTypesAsync(input.DocumentTypes, ct) : null;
            actions.Move(item, VerificationCaseStatus.AWAITING_OWNER, reason, now);
            item.DecisionReason = reason;
            if (item.Kind == VerificationCaseKind.REVERIFICATION)
            {
                if (types is not null)
                {
                    item.RequestedDocumentTypes = types;
                    if (await actions.MandatoryAsync(types, ct))
                        item.Severity = VerificationSeverity.SUSPEND;
                }
                // A returned request always gets 14 days, for companies as for associations.
                item.DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays);
            }

            store.Add(MembershipNotifications.Verification(item, "MORE_INFO", now));
        }, ct);
    }
}
