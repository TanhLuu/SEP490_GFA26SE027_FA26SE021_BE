using BizConnect.CompanyMembership.Application.Business;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Infrastructure.Business;

public sealed record AiAssistantAccountSnapshot(Guid TenantId, string ExternalActorId, Guid CompanyId,
    DateTimeOffset ObservedAt, string MembershipStatus, DateTimeOffset? MembershipEndsAt,
    string? PackageName, string? MembershipFeeStatus, DateTimeOffset? PackageEndsAt = null);

/// <summary>Read only, bounded, fresh owner facts. No contact data, payment links or mutation tools.</summary>
public sealed class AiAssistantAccountReader(ICompanyStore store, TimeProvider clock, IBillingMembershipFeeClient? billing)
{
    public async Task<AiAssistantAccountSnapshot> ReadAsync(Guid tenant, Guid actor, AiAssistantOwnerScope scope, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        if (await store.FindAsync<Company>(x => x.CompanyId == scope.CompanyId && x.Status == CompanyStatus.ACTIVE, ct) is null)
            throw new BusinessException(403, "ACTIVE_COMPANY_REQUIRED");
        var member = await store.FindAsync<Membership>(x => x.TenantId == tenant && x.CompanyId == scope.CompanyId
            && x.Status == MembershipStatus.ACTIVE && (x.StartsAt == null || x.StartsAt <= now)
            && (x.EndsAt == null || x.EndsAt > now), ct)
            ?? throw new BusinessException(403, "ACTIVE_MEMBERSHIP_REQUIRED");
        var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId, ct);
        var active = terms.Where(x => x.Status == "PAID" && x.StartsAt <= now && x.EndsAt > now)
            .OrderByDescending(x => x.StartsAt).ThenBy(x => x.SubscriptionId).FirstOrDefault();
        var version = active is null ? null : await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == active.PackageVersionId, ct);
        var latest = terms.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.SubscriptionId).FirstOrDefault();
        string? status = null;
        if (latest?.BillingInvoiceId is not null && billing is not null)
        {
            // A failed optional lookup must not delay even a greeting for the
            // Billing client's entire timeout, or turn unknown into "unpaid".
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(1));
            try
            {
                var invoice = await billing.FindBySourceAsync(tenant, latest.SubscriptionId, deadline.Token);
                if (invoice is not null && invoice.TenantId == tenant && invoice.SourceType == "MEMBERSHIP_FEE"
                    && invoice.SourceId == latest.SubscriptionId && invoice.InvoiceId == latest.BillingInvoiceId
                    && invoice.PayerType == "COMPANY" && invoice.PayerId == scope.CompanyId
                    && invoice.PayeeType == "TENANT" && invoice.PayeeId == tenant
                    && invoice.Status is "DRAFT" or "ISSUED" or "PAID" or "VOID") status = invoice.Status;
            }
            catch (BusinessException) { /* Unknown remains unknown. No projection-based payment assertion. */ }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        }
        var name = version?.Name;
        if (name?.Length > 200) name = name[..200];
        return new(tenant, actor.ToString("D"), scope.CompanyId, now, "ACTIVE", member.EndsAt, name, status, active?.EndsAt);
    }
}
