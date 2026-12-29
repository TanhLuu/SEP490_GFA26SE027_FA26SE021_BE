using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipPackages;
using BizConnect.CompanyMembership.Application.Features.Memberships;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling;
public sealed class BillingInvoiceStatusHandlerActions(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships)
{
    private readonly ICompanyDataStore store = store;
    private readonly TimeProvider clock = clock;
    private readonly IBillingMembershipFeeClient billing = billing;
    private readonly IMembershipStore memberships = memberships;
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    public async Task<string?> ApplyPackagePaymentAsync(MembershipPackageSubscription term, InvoiceStatusChangedV1 payload, CancellationToken ct)
    {
        var member = await memberships.LockMembershipAsync(term.MembershipId, payload.TenantId, ct);
        // Reload under the membership lock: distinct delivery IDs can describe the same payment.
        term = await memberships.LockPackageSubscriptionAsync(term.SubscriptionId, ct) ?? term;
        if (member is null || member.CompanyId != payload.PayerId || member.TenantId != payload.PayeeId || term.BillingInvoiceId != payload.InvoiceId)
            return "BILLING_EVENT_CORRELATION_MISMATCH";
        if (payload.OccurredAt < term.CreatedAt || payload.OccurredAt > clock.GetUtcNow().AddSeconds(30))
            return "BILLING_EVENT_STALE_OR_FUTURE";
        if (term.Status != PackageSubscriptionStatus.PENDING)
            return null; // Another PAID event cannot append a second period.
        BillingInvoiceReference? current;
        try
        {
            current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct);
        }
        catch (BusinessException failure)
        {
            return failure.Code;
        }

        if (current is null || current.InvoiceId != payload.InvoiceId || current.SourceId != term.SubscriptionId || current.TenantId != member.TenantId || current.PayerId != member.CompanyId || current.PayeeId != member.TenantId || current.SourceType != "MEMBERSHIP_FEE" || current.PayerType != "COMPANY" || current.PayeeType != "TENANT")
            return "BILLING_CURRENT_PAID_EVIDENCE_REQUIRED";
        if (payload.ToStatus != current.Status)
            return payload.ToStatus == "PAID" ? "BILLING_CURRENT_PAID_EVIDENCE_REQUIRED" : null;
        return await ApplyCurrentAsync(member, term, current, "VERIFIED_BILLING_PAID", ct);
    }

    public async Task<string?> ApplyCurrentAsync(Membership member, MembershipPackageSubscription term, BillingInvoiceReference current, string source, CancellationToken ct)
    {
        if (current.Status == "VOID")
        {
            await VoidAsync(member, term, current.InvoiceId, ct);
            return null;
        }

        if (current.Status != "PAID")
            return null;
        if (member.Status == MembershipStatus.CANCELLED)
            return "MEMBERSHIP_PAYMENT_ACTIVATION_NOT_ALLOWED";
        var deferredBy = member.Status == MembershipStatus.SUSPENDED ? "MEMBERSHIP_SUSPENDED" : await store.FindAsync<Company>(x => x.CompanyId == member.CompanyId && x.Status == CompanyStatus.SUSPENDED, ct)is not null ? "COMPANY_SUSPENDED" : null;
        if (deferredBy is not null)
        {
            // The money is kept by Billing; the term stays PENDING and starts when the association restores the
            // member or the platform restores the company, whichever suspension holds it.
            if (await store.FindAsync<MembershipHistory>(x => x.MembershipId == member.MembershipId && x.EventType == DeferredEvent && x.OccurredAt >= term.CreatedAt, ct)is null)
                store.Add(MembershipBillingRules.History(member, DeferredEvent, member.Status, null, clock.GetUtcNow(), deferredBy));
            return null;
        }

        return await ActivateAsync(member, term, current.InvoiceId, source, ct);
    }

    /// <summary>Pending terms of a membership whose Billing invoice is already paid (read only).</summary>
    public async Task<IReadOnlyList<MembershipPackageSubscription>> PaidPendingAsync(Membership member, CancellationToken ct)
    {
        var pending = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId && x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null, ct);
        var paid = new List<MembershipPackageSubscription>();
        foreach (var term in pending.OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId))
        {
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct);
            if (current is { Status: "PAID", SourceType: "MEMBERSHIP_FEE", PayerType: "COMPANY" } && current.InvoiceId == term.BillingInvoiceId && current.PayerId == member.CompanyId && current.PayeeId == member.TenantId)
                paid.Add(term);
        }

        return paid;
    }

    public const string DeferredEvent = "PACKAGE_PAID_ACTIVATION_DEFERRED";
    private const string DeferredActivation = "DEFERRED_BILLING_PAID";
    public async Task VoidAsync(Membership member, MembershipPackageSubscription term, Guid invoiceId, CancellationToken ct)
    {
        var wasPending = term.Status == PackageSubscriptionStatus.PENDING;
        term.Status = PackageSubscriptionStatus.VOID;
        if (!wasPending)
            return;
        var from = member.Status;
        await MembershipPackageTransitions.EndUnpaidAsync(store, member, invoiceId, clock.GetUtcNow(), ct);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_VOID", from, null, clock.GetUtcNow(), PackageVoidReasons.BillingVoid));
    }

    public async Task<string?> ActivateAsync(Membership member, MembershipPackageSubscription term, Guid invoiceId, string source, CancellationToken ct)
    {
        var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct);
        if (offer is null)
            return "PACKAGE_VERSION_MISSING";
        var now = clock.GetUtcNow();
        if (term.Operation == MembershipPackageOperation.CHANGE_PLAN)
        {
            term.BillingInvoiceId = invoiceId;
            await MembershipPackageTransitions.ApplyNowAsync(store, memberships, member, term, offer, now, source, ct);
            return null;
        }

        // Explicit renewals keep the period agreed at purchase, like Platform subscriptions.
        // Legacy generic purchases retain their original activation-on-payment behavior.
        // A renewal whose payment had to wait for the end of a suspension starts then, or at the end of the old term if
        // that is later: the paid period is never spent while the member could not use it.
        var deferred = source == DeferredActivation || await store.FindAsync<MembershipHistory>(x => x.MembershipId == member.MembershipId && x.EventType == DeferredEvent && x.OccurredAt >= term.CreatedAt, ct) is not null;
        var referenceTime = term.Operation == MembershipPackageOperation.RENEW && !deferred ? term.CreatedAt : now;
        var start = member.EndsAt is { } end && end > referenceTime ? end : referenceTime;
        term.StartsAt = start;
        term.EndsAt = PackageTermRules.End(start, offer.BillingCycle);
        term.Status = PackageSubscriptionStatus.PAID;
        var from = member.Status;
        if (start > now && member.Status == MembershipStatus.ACTIVE)
        {
            // Payment extends continuous membership coverage, but it cannot
            // switch the package or current invoice before the next term starts.
            member.EndsAt = term.EndsAt;
            member.UpdatedAt = now;
            store.Touch(member);
            store.Add(MembershipBillingRules.History(member, "PACKAGE_PAID", from, null, now, "PREPAID_NEXT_TERM"));
            return null;
        }

        member.Status = MembershipStatus.ACTIVE;
        member.PackageId = offer.PackageId;
        member.StartsAt ??= start;
        member.EndsAt = term.EndsAt;
        member.ActivatedAt ??= now;
        member.BillingInvoiceId = invoiceId;
        member.UpdatedAt = now;
        store.Touch(member);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_PAID", from, null, now, source));
        store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1", new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, term.SubscriptionId, term.PackageVersionId, member.EndsAt }, now));
        return null;
    }

    /// <summary>Formerly the internal request BillingStatusActivateDeferredCommand.</summary>
    public async Task<int> BillingStatusActivateDeferredAsync(Guid companyId, CancellationToken ct){
        var members = (await store.ListAsync<Membership>(x => x.CompanyId == companyId, ct)).ToDictionary(x => x.MembershipId);
        var ids = members.Keys.ToArray();
        var pending = await store.ListAsync<MembershipPackageSubscription>(x => ids.Contains(x.MembershipId) && x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null,
            members.Values.Select(x => x.TenantId).ToArray(), ct);
        var activated = 0;
        foreach (var candidate in pending.OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId))
        {
            var member = await memberships.LockMembershipAsync(candidate.MembershipId, members[candidate.MembershipId].TenantId, ct);
            var term = await memberships.LockPackageSubscriptionAsync(candidate.SubscriptionId, ct) ?? candidate;
            if (member is null || term.Status != PackageSubscriptionStatus.PENDING || member.Status is MembershipStatus.CANCELLED or MembershipStatus.SUSPENDED)
                continue;
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct);
            if (current is null || current.InvoiceId != term.BillingInvoiceId || current.SourceType != "MEMBERSHIP_FEE" || current.PayerType != "COMPANY" || current.PayerId != member.CompanyId || current.PayeeId != member.TenantId)
                continue;
            if (current.Status == "VOID")
            {
                await VoidAsync(member, term, current.InvoiceId, ct);
                continue;
            }

            if (current.Status != "PAID")
                continue;
            if (await ActivateAsync(member, term, current.InvoiceId, DeferredActivation, ct)is null)
                activated++;
        }

        return activated;
    }

    /// <summary>Formerly the internal request BillingStatusActivateDeferredForMembershipCommand.</summary>
    public async Task<int> BillingStatusActivateDeferredForMembershipAsync(Membership member, IReadOnlyList<MembershipPackageSubscription> paid, CancellationToken ct){
        if (paid.Count == 0 || member.Status is MembershipStatus.CANCELLED or MembershipStatus.SUSPENDED)
            return 0;
        if (await store.FindAsync<Company>(x => x.CompanyId == member.CompanyId && x.Status == CompanyStatus.SUSPENDED, ct)is not null)
            return 0;
        var activated = 0;
        foreach (var candidate in paid)
        {
            var term = await memberships.LockPackageSubscriptionAsync(candidate.SubscriptionId, ct) ?? candidate;
            if (term.Status != PackageSubscriptionStatus.PENDING || term.BillingInvoiceId is not { } invoice)
                continue;
            if (await ActivateAsync(member, term, invoice, DeferredActivation, ct)is null)
                activated++;
        }

        return activated;
    }

    /// <summary>Formerly the internal request BillingStatusAdvanceScheduledCommand.</summary>
    public Task<bool> BillingStatusAdvanceScheduledAsync(Guid membershipId, Guid tenantId, CancellationToken ct){
        return store.SerializedAsync(tenantId, async () =>
        {
            var member = await memberships.LockMembershipAsync(membershipId, tenantId, ct);
            if (member?.Status != MembershipStatus.ACTIVE)
                return false;
            var now = clock.GetUtcNow();
            var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == membershipId && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now && x.BillingInvoiceId != null, ct);
            var term = terms.OrderByDescending(x => x.StartsAt).ThenBy(x => x.SubscriptionId).FirstOrDefault();
            if (term is null || member.BillingInvoiceId == term.BillingInvoiceId)
                return false;
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct) ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            member.PackageId = offer.PackageId;
            member.BillingInvoiceId = term.BillingInvoiceId;
            member.UpdatedAt = now;
            store.Touch(member);
            store.Add(MembershipBillingRules.History(member, "PACKAGE_TERM_STARTED", member.Status, null, now, "PREPAID_NEXT_TERM"));
            store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1", new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, term.SubscriptionId, term.PackageVersionId, member.EndsAt }, now));
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }

    /// <summary>Formerly the internal request BillingStatusReconcilePurchaseCommand.</summary>
    public async Task BillingStatusReconcilePurchaseAsync(Guid subscriptionId, CancellationToken ct){
        var candidate = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        var membership = await store.FindAsync<Membership>(x => x.MembershipId == candidate.MembershipId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        await store.SerializedAsync(subscriptionId, async () =>
        {
            var member = await memberships.LockMembershipAsync(membership.MembershipId, membership.TenantId, ct) ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            var term = await memberships.LockPackageSubscriptionAsync(subscriptionId, ct) ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
            if (term.Status != PackageSubscriptionStatus.PENDING || term.BillingInvoiceId is null)
                return false;
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct) ?? throw new BusinessException(503, "BILLING_INVOICE_NOT_FOUND");
            Rules.Require(current.InvoiceId == term.BillingInvoiceId && current.TenantId == member.TenantId && current.SourceType == "MEMBERSHIP_FEE" && current.SourceId == term.SubscriptionId && current.PayerType == "COMPANY" && current.PayerId == member.CompanyId && current.PayeeType == "TENANT" && current.PayeeId == member.TenantId && current.DueAt == term.DueAt, 409, "BILLING_CORRELATION_CONFLICT");
            var error = await ApplyCurrentAsync(member, term, current, "RECONCILED_BILLING_PAID", ct);
            if (error is not null)
                throw new BusinessException(409, error);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }
}
