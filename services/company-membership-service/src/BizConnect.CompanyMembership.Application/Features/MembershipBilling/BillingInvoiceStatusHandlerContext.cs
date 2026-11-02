using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling;
public abstract class BillingInvoiceStatusHandlerContext(ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing, IMembershipStore memberships, MediatR.ISender mediator)
{
    protected readonly ICompanyDataStore store = store;
    protected readonly TimeProvider clock = clock;
    protected readonly IBillingMembershipFeeClient billing = billing;
    protected readonly IMembershipStore memberships = memberships;
    protected readonly MediatR.ISender mediator = mediator;
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };
    protected async Task<string?> ApplyPackagePaymentAsync(MembershipPackageSubscription term, InvoiceStatusChangedV1 payload, CancellationToken ct)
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

    protected async Task<string?> ApplyCurrentAsync(Membership member, MembershipPackageSubscription term, BillingInvoiceReference current, string source, CancellationToken ct)
    {
        if (current.Status == "VOID")
        {
            Void(member, term, current.InvoiceId);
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

    protected const string DeferredEvent = "PACKAGE_PAID_ACTIVATION_DEFERRED";
    protected void Void(Membership member, MembershipPackageSubscription term, Guid invoiceId)
    {
        var wasPending = term.Status == PackageSubscriptionStatus.PENDING;
        term.Status = PackageSubscriptionStatus.VOID;
        if (member.Status == MembershipStatus.PENDING_FEE && member.BillingInvoiceId == invoiceId)
        {
            member.BillingInvoiceId = null;
            member.UpdatedAt = clock.GetUtcNow();
            store.Touch(member);
        }

        if (wasPending)
            store.Add(MembershipBillingRules.History(member, "PACKAGE_VOID", member.Status, null, clock.GetUtcNow(), PackageVoidReasons.BillingVoid));
    }

    protected async Task<string?> ActivateAsync(Membership member, MembershipPackageSubscription term, Guid invoiceId, string source, CancellationToken ct)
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
        var referenceTime = term.Operation == MembershipPackageOperation.RENEW ? term.CreatedAt : now;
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
}
