using System.ComponentModel.DataAnnotations;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class CompanyStatusInput : VersionCommand
{
    [Required, StringLength(500)] public string Reason { get; init; } = "";
}

/// <summary>
/// Platform suspension of a company's business activity. The owner can still sign in, read the company, its invoices
/// and the reason; every activity guarded by an ACTIVE company is refused. Accounts, association memberships and
/// AA-suspended memberships are never changed here: each state keeps its own reason and owner.
/// </summary>
public sealed class CompanySuspensionService(ICompanyStore store, IBusinessActor actor, TimeProvider clock, BillingInvoiceStatusHandler billing)
{
    public async Task<Company> SuspendAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var reason = Reason(input.Reason);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await LoadAsync(companyId, input, ct);
            SuspendLoaded(company, reason);
            await store.SaveAsync(ct);
            return company;
        }, ct);
    }

    public async Task<Company> RestoreAsync(Guid companyId, CompanyStatusInput input, CancellationToken ct)
    {
        await actor.SuperAdminAsync(ct);
        var reason = Reason(input.Reason);
        return await store.SerializedAsync(companyId, async () =>
        {
            var company = await LoadAsync(companyId, input, ct);
            await RestoreLoadedAsync(company, reason, ct);
            await store.SaveAsync(ct);
            return company;
        }, ct);
    }

    /// <summary>Suspends a company already loaded inside the caller's serialized transaction (verification cases).</summary>
    internal void SuspendLoaded(Company company, string reason)
    {
        Rules.Require(company.Status == CompanyStatus.ACTIVE, 409, "INVALID_COMPANY_TRANSITION");
        Apply(company, CompanyStatus.SUSPENDED, reason);
    }

    /// <summary>Restores a company already loaded inside the caller's serialized transaction.</summary>
    internal async Task RestoreLoadedAsync(Company company, string reason, CancellationToken ct)
    {
        Rules.Require(company.Status == CompanyStatus.SUSPENDED, 409, "INVALID_COMPANY_TRANSITION");
        Apply(company, CompanyStatus.ACTIVE, reason);
        // Only local changes are committed here. Billing reads the committed company status for new payments.
        await billing.ActivateDeferredAsync(company.CompanyId, ct);
    }

    private static string Reason(string? value)
    {
        Rules.Require(!string.IsNullOrWhiteSpace(value) && value.Trim().Length <= 500 && !value.Any(char.IsControl), 400, "COMPANY_STATUS_REASON_REQUIRED");
        return value!.Trim();
    }

    private async Task<Company> LoadAsync(Guid companyId, VersionCommand input, CancellationToken ct)
    {
        var company = await store.FindAsync<Company>(x => x.CompanyId == companyId && x.VerifiedAt != null, ct)
            ?? throw new BusinessException(404, "COMPANY_NOT_FOUND");
        Rules.Version(company.Version, input.Version);
        return company;
    }

    private void Apply(Company company, CompanyStatus status, string reason)
    {
        var now = clock.GetUtcNow();
        company.Status = status; company.StatusReason = reason;
        company.StatusChangedAt = company.UpdatedAt = now; company.StatusChangedByAccountId = actor.AccountId;
        store.Touch(company);
        store.Add(MembershipNotifications.CompanyStatus(company, now));
    }
}
