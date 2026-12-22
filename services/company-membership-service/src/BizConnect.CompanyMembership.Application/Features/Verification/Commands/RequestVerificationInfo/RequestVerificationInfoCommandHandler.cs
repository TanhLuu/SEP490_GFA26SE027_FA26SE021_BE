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
        return await actions.DecideAsync(caseId, input.Version, async (item, company, now) =>
        {
            Rules.Require(item.Status == VerificationCaseStatus.SUBMITTED, 409, "INVALID_VERIFICATION_TRANSITION");
            var required = await actions.RequiredTypesAsync(ct);
            var types = input.DocumentTypes is { Length: > 0 } ? await actions.DocumentTypesAsync(input.DocumentTypes, ct) : null;
            if (await actions.SelfSubmittedAsync(item, ct))
            {
                // What the owner adds on their own stays optional and stays theirs: mandatory documents get their own request.
                Rules.Require(types is null, 400, "VERIFICATION_CASE_SELF_SUBMITTED");
                await actions.RequireConsequenceAsync(input.Consequence, item, company, required, x => x.RequestMoreInfo, ct);
                item.DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays);
            }
            else if (item.Kind == VerificationCaseKind.REVERIFICATION)
            {
                // The mandatory types of this request stay in it: their files are already there, so the owner sends
                // only what is new, and the request never loses what every company must hold. Without a new list, types
                // that stopped being mandatory leave an otherwise mandatory request.
                var kept = CompanyVerificationActions.Mandatory(item.RequestedDocumentTypes, required);
                var requested = types is not null ? kept.Union(types, StringComparer.Ordinal).ToArray() : kept.Length > 0 ? kept : item.RequestedDocumentTypes;
                Rules.Require(types is null || requested.Length <= CompanyVerificationRules.MaximumRequestedTypes, 400, "VERIFICATION_DOCUMENT_TYPES_LIMIT");
                var severity = CompanyVerificationActions.Severity(requested, required);
                await actions.RequireConsequenceAsync(input.Consequence, item, company, required, x => types is null ? x.RequestMoreInfo : severity == VerificationSeverity.SUSPEND ? x.RequestMoreInfoMandatory : x.RequestMoreInfoOptional, ct);
                item.Severity = severity;
                item.RequestedDocumentTypes = requested;
                if (item.Severity != VerificationSeverity.SUSPEND)
                    await actions.ReleaseSuspensionAsync(item, company, ct);
                // A returned request always gets 14 days, for companies as for associations.
                item.DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays);
            }
            else
                await actions.RequireConsequenceAsync(input.Consequence, item, company, required, x => x.RequestMoreInfo, ct);

            actions.Move(item, VerificationCaseStatus.AWAITING_OWNER, reason, now);
            item.DecisionReason = reason;
            store.Add(MembershipNotifications.Verification(item, "MORE_INFO", now));
        }, ct);
    }
}
