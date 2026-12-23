using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.Features.Companies;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using BizConnect.CompanyMembership.Domain.Rules;
using System.ComponentModel.DataAnnotations;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.Companies;
public sealed class CompanySuspensionActions(BillingInvoiceStatusHandlerActions billingInvoiceStatusHandlerActions, ICompanyDataStore store, IBusinessActor actor, TimeProvider clock)
{
    private readonly ICompanyDataStore store = store;
    private readonly IBusinessActor actor = actor;
    private readonly TimeProvider clock = clock;
    public static string Reason(string? value)
    {
        Rules.Require(!string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 500 && !value.Any(char.IsControl), 400, "COMPANY_STATUS_REASON_REQUIRED");
        return value!.Trim();
    }

    public async Task<Company> LoadAsync(Guid companyId, VersionCommand input, CancellationToken ct)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId && x.VerifiedAt != null, ct) ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        Rules.Version(company.Version, input.Version);
        return company;
    }

    public void Apply(Company company, CompanyStatus status, string reason)
    {
        var now = clock.GetUtcNow();
        company.Status = status;
        company.StatusReason = reason;
        company.StatusChangedAt = company.UpdatedAt = now;
        company.StatusChangedByAccountId = actor.AccountId;
        store.Touch(company);
        store.Add(MembershipNotifications.CompanyStatus(company, now));
    }

    /// <summary>Formerly the internal request CompanyRestoreLoadedCommand.</summary>
    public async Task CompanyRestoreLoadedAsync(Company company, string reason, CancellationToken ct){
        Rules.Require(company.Status == CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_TRANSITION");
        Apply(company, CompanyStatus.ACTIVE, reason);
        // Only local changes are committed here. Billing reads the committed company status for new payments.
        await billingInvoiceStatusHandlerActions.BillingStatusActivateDeferredAsync(company.CompanyId, ct);
    }

    /// <summary>Formerly the internal request CompanySuspendLoadedCommand.</summary>
    public Task CompanySuspendLoadedAsync(Company company, string reason, CancellationToken ct){
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "INVALID_COMPANY_TRANSITION");
        Apply(company, CompanyStatus.SUSPENDED, reason);
        return Task.CompletedTask;
    }

    /// <summary>Formerly the internal request CompanyRestoreCommand.</summary>
    public async Task<Company> CompanyRestoreAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct){
        await actor.SuperAdminAsync(ct);
        var reason = CompanySuspensionActions.Reason(input.Reason);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await LoadAsync(companyId, input, ct);
            await this.CompanyRestoreLoadedAsync(company, reason, ct);
            await ReleaseVerificationSuspensionsAsync(companyId, restored: true, ct);
            await store.SaveAsync(ct);
            return company;
        }, ct);
    }

    /// <summary>Formerly the internal request CompanySuspendCommand.</summary>
    public async Task<Company> CompanySuspendAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct){
        await actor.SuperAdminAsync(ct);
        var reason = CompanySuspensionActions.Reason(input.Reason);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await LoadAsync(companyId, input, ct);
            await this.CompanySuspendLoadedAsync(company, reason, default);
            await ReleaseVerificationSuspensionsAsync(companyId, restored: false, ct);
            await store.SaveAsync(ct);
            return company;
        }, ct);
    }

    // Only an explicit SA status decision takes ownership away from verification workflows. A restoration also gives an
    // overdue request a fresh deadline: otherwise the next enforcement pass would suspend the company again at once.
    private async Task ReleaseVerificationSuspensionsAsync(Guid companyId, bool restored, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var cases = await store.ListAsync<CompanyVerificationCase>(x => x.CompanyId == companyId && (x.SuspendedByCase ||
            restored && x.Severity == VerificationSeverity.SUSPEND && x.Status == VerificationCaseStatus.AWAITING_OWNER && x.DueAt != null && x.DueAt <= now), ct);
        foreach (var found in cases)
        {
            // ListAsync returns snapshots. Load the tracked case before changing persisted fields.
            var item = await store.FindAsync<CompanyVerificationCase>(x => x.CaseId == found.CaseId && x.CompanyId == companyId, ct);
            if (item is null)
                continue;
            var overdue = restored && item.Severity == VerificationSeverity.SUSPEND && item.Status == VerificationCaseStatus.AWAITING_OWNER && item.DueAt is { } due && due <= now;
            if (!item.SuspendedByCase && !overdue)
                continue;
            item.SuspendedByCase = false;
            if (overdue)
                item.DueAt = now.AddDays(CompanyVerificationRules.DefaultDueDays);
            item.UpdatedAt = now;
            store.Touch(item);
        }
    }
}
