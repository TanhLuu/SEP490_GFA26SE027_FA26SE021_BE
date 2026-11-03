using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.Verification;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.Verification.Commands.OpenReverification;
public sealed class OpenReverificationCommandHandler(CompanySuspensionActions companySuspensionActions, CompanyVerificationActions actions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock) : IRequestHandler<OpenReverificationCommand, VerificationCaseView>
{
    public async Task<VerificationCaseView> Handle(OpenReverificationCommand request, CancellationToken ct)
    {
        var companyId = request.CompanyId;
        var input = request.Input;
        await actor.SuperAdminAsync(ct);
        var reason = CompanyVerificationActions.Text(input.Reason, 10, 2000, "VERIFICATION_REASON_REQUIRED");
        Rules.Require(input.Severity is not null && Enum.IsDefined(input.Severity.Value), 400, "VERIFICATION_SEVERITY_REQUIRED");
        Rules.Require(input.DueDays is >= 1 and <= 90, 400, "VERIFICATION_DUE_DAYS_INVALID");
        var types = await actions.DocumentTypesAsync(input.DocumentTypes, ct);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await store.FindAsync<Company>(x => x.CompanyId == companyId && x.VerifiedAt != null, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
            Rules.Require(company.Status is CompanyStatus.ACTIVE or CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_STATE");
            Rules.Require(await actions.OpenCaseAsync(companyId, VerificationCaseKind.REVERIFICATION, ct)is null, 409, "VERIFICATION_CASE_ALREADY_OPEN");
            var now = clock.GetUtcNow();
            var item = new CompanyVerificationCase
            {
                CaseId = Guid.NewGuid(),
                CompanyId = companyId,
                Kind = VerificationCaseKind.REVERIFICATION,
                Status = VerificationCaseStatus.AWAITING_OWNER,
                Severity = input.Severity,
                Reason = reason,
                RequestedDocumentTypes = types,
                DueAt = now.AddDays(input.DueDays),
                DecisionReason = reason,
                OpenedByAccountId = actor.AccountId,
                CreatedAt = now,
                UpdatedAt = now
            };
            // A company already suspended for another reason keeps that suspension; this case does not own it.
            if (input.Severity == VerificationSeverity.SUSPEND && company.Status == CompanyStatus.ACTIVE)
            {
                await companySuspensionActions.CompanySuspendLoadedAsync(company, CompanyVerificationActions.Clip("Yêu cầu xác minh lại: " + reason), default);
                item.SuspendedByCase = true;
            }

            store.Add(item);
            actions.AddHistory(item, null, VerificationCaseStatus.AWAITING_OWNER, reason, now);
            store.Add(MembershipNotifications.Verification(item, "REQUESTED", now));
            await store.SaveAsync(ct);
            return await actions.ViewAsync(item, company, ct);
        }, ct);
    }
}
