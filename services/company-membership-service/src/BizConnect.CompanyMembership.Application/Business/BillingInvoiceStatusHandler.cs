using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed class BillingInvoiceStatusHandler(ICompanyStore store, TimeProvider clock, IBillingMembershipFeeClient billing)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };
    // Only a trusted Billing consumer adapter may call this port. No public fake-event endpoint.
    public Task<BillingEventResult> HandleVerifiedBillingAsync(BillingInvoiceEvent message, CancellationToken ct, int? expectedRetryCount = null)
    {
        Rules.Require(message.EventId != Guid.Empty, 400, "INVALID_EVENT_ID");
        return store.SerializedAsync<BillingEventResult>(message.EventId, async () =>
        {
            InvoiceStatusChangedV1? payload = null;
            var error = message.EventType != MembershipBillingRules.StatusChanged ? "UNSUPPORTED_EVENT_TYPE" :
                message.PayloadVersion != 1 ? "UNSUPPORTED_PAYLOAD_VERSION" : null;
            if (error is null)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(message.Payload) || message.Payload.Length > 16384) throw new JsonException();
                    payload = JsonSerializer.Deserialize<InvoiceStatusChangedV1>(message.Payload, Json);
                }
                catch (JsonException) { error = "INVALID_EVENT_PAYLOAD"; }
                if (error is null && (payload is null || payload.InvoiceId == Guid.Empty || payload.SourceId == Guid.Empty ||
                    payload.TenantId == Guid.Empty || payload.PayerId == Guid.Empty || payload.PayeeId is null))
                    error = "INVALID_EVENT_PAYLOAD";
                if (error is null && (payload!.PayeeId == Guid.Empty || payload.OccurredAt == default || payload.OccurredAt.Offset != TimeSpan.Zero ||
                    !MembershipBillingRules.SamePersistedInstant(message.OccurredAt, payload.OccurredAt) || !MembershipBillingRules.InvoiceStatus(payload.FromStatus) ||
                    !MembershipBillingRules.InvoiceStatus(payload.ToStatus))) error = "INVALID_EVENT_PAYLOAD";
                if (error is null && (payload!.SourceType != "MEMBERSHIP_FEE" || payload.PayerType != "COMPANY" || payload.PayeeType != "TENANT"))
                    error = "BILLING_EVENT_CORRELATION_MISMATCH";
            }
            // Invalid/unrecognized input is not retained wholesale in JSON or diagnostics.
            var safePayload = error is null ? JsonSerializer.Serialize(payload, Json) : "{}";
            var inbox = await store.FindAsync<InboxMessage>(x => x.EventId == message.EventId, ct);
            // Compare under the existing advisory transaction lock: concurrent retry workers
            // cannot consume the same retry slot or defeat durable backoff.
            if (expectedRetryCount is not null && (inbox is null || inbox.Status != InboxStatus.FAILED ||
                inbox.RetryCount != expectedRetryCount || inbox.RetryCount >= 8))
                return new(false, true, "RETRY_ALREADY_CLAIMED");
            if (inbox is not null && inbox.Status == InboxStatus.PROCESSED)
            {
                var original = JsonSerializer.Deserialize<InvoiceStatusChangedV1>(inbox.Payload, Json);
                return error is null && original == payload ? new(true, true, null) : new(false, true, "EVENT_ID_CONFLICT");
            }
            if (inbox is null)
            {
                inbox = new InboxMessage { EventId = message.EventId, EventType = MembershipBillingRules.StatusChanged,
                    ProducerService = "billing-payment-service", AggregateType = "Invoice", AggregateId = payload?.InvoiceId,
                    PayloadVersion = 1, Payload = safePayload, OccurredAt = payload?.OccurredAt.ToUniversalTime() ?? clock.GetUtcNow(),
                    ReceivedAt = clock.GetUtcNow(), Status = InboxStatus.PENDING };
                store.Add(inbox);
            }
            else
            {
                // A failed correlation may be retried after invoice provisioning commits; do not
                // accept changed material facts under an already retained event identity.
                if (inbox.Payload != "{}" && (error is not null || JsonSerializer.Deserialize<InvoiceStatusChangedV1>(inbox.Payload, Json) != payload))
                    return new(false, true, "EVENT_ID_CONFLICT");
                inbox.RetryCount++; inbox.Payload = safePayload;
            }
            if (error is null)
            {
                var term = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == payload!.SourceId, ct);
                if (term is not null)
                    error = await ApplyPackagePaymentAsync(term, payload!, ct);
                else error = "BILLING_EVENT_CORRELATION_MISMATCH";
            }
            inbox.Status = error is null ? InboxStatus.PROCESSED : InboxStatus.FAILED;
            inbox.LastError = error; inbox.ProcessedAt = error is null ? clock.GetUtcNow() : null;
            await store.SaveAsync(ct);
            return new(error is null, false, error);
        }, ct);
    }

    private async Task<string?> ApplyPackagePaymentAsync(MembershipPackageSubscription term, InvoiceStatusChangedV1 payload, CancellationToken ct)
    {
        var member = await store.LockMembershipAsync(term.MembershipId, payload.TenantId, ct);
        // Reload under the membership lock: distinct delivery IDs can describe the same payment.
        term = await store.LockPackageSubscriptionAsync(term.SubscriptionId, ct) ?? term;
        if (member is null || member.CompanyId != payload.PayerId || member.TenantId != payload.PayeeId || term.BillingInvoiceId != payload.InvoiceId)
            return "BILLING_EVENT_CORRELATION_MISMATCH";
        if (payload.OccurredAt < term.CreatedAt || payload.OccurredAt > clock.GetUtcNow().AddSeconds(30)) return "BILLING_EVENT_STALE_OR_FUTURE";
        if (term.Status != PackageSubscriptionStatus.PENDING) return null; // Another PAID event cannot append a second period.
        BillingInvoiceReference? current;
        try { current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct); }
        catch (BusinessException failure) { return failure.Code; }
        if (current is null || current.InvoiceId != payload.InvoiceId || current.SourceId != term.SubscriptionId ||
            current.TenantId != member.TenantId || current.PayerId != member.CompanyId || current.PayeeId != member.TenantId ||
            current.SourceType != "MEMBERSHIP_FEE" || current.PayerType != "COMPANY" || current.PayeeType != "TENANT")
            return "BILLING_CURRENT_PAID_EVIDENCE_REQUIRED";
        if (payload.ToStatus != current.Status) return payload.ToStatus == "PAID" ? "BILLING_CURRENT_PAID_EVIDENCE_REQUIRED" : null;
        return await ApplyCurrentAsync(member, term, current, "VERIFIED_BILLING_PAID", ct);
    }

    // Recovery uses the authenticated Billing service contract, never browser redirect parameters or fabricated broker events.
    public async Task ReconcilePurchaseAsync(Guid subscriptionId, CancellationToken ct)
    {
        var candidate = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == subscriptionId, ct)
            ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
        var membership = await store.FindAsync<Membership>(x => x.MembershipId == candidate.MembershipId, ct)
            ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
        await store.SerializedAsync(subscriptionId, async () =>
        {
            var member = await store.LockMembershipAsync(membership.MembershipId, membership.TenantId, ct)
                ?? throw new BusinessException(404, "MEMBERSHIP_NOT_FOUND");
            var term = await store.LockPackageSubscriptionAsync(subscriptionId, ct)
                ?? throw new BusinessException(404, "PACKAGE_SUBSCRIPTION_NOT_FOUND");
            if (term.Status != PackageSubscriptionStatus.PENDING || term.BillingInvoiceId is null) return false;
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct)
                ?? throw new BusinessException(503, "BILLING_INVOICE_NOT_FOUND");
            Rules.Require(current.InvoiceId == term.BillingInvoiceId && current.TenantId == member.TenantId &&
                current.SourceType == "MEMBERSHIP_FEE" && current.SourceId == term.SubscriptionId &&
                current.PayerType == "COMPANY" && current.PayerId == member.CompanyId &&
                current.PayeeType == "TENANT" && current.PayeeId == member.TenantId && current.DueAt == term.DueAt,
                409, "BILLING_CORRELATION_CONFLICT");
            var error = await ApplyCurrentAsync(member, term, current, "RECONCILED_BILLING_PAID", ct);
            if (error is not null) throw new BusinessException(409, error);
            await store.SaveAsync(ct);
            return true;
        }, ct);
    }

    private async Task<string?> ApplyCurrentAsync(Membership member, MembershipPackageSubscription term,
        BillingInvoiceReference current, string source, CancellationToken ct)
    {
        if (current.Status == "VOID")
        {
            Void(member, term, current.InvoiceId);
            return null;
        }
        if (current.Status != "PAID") return null;
        if (member.Status == MembershipStatus.CANCELLED) return "MEMBERSHIP_PAYMENT_ACTIVATION_NOT_ALLOWED";
        var deferredBy = member.Status == MembershipStatus.SUSPENDED ? "MEMBERSHIP_SUSPENDED"
            : await store.FindAsync<Company>(x => x.CompanyId == member.CompanyId && x.Status == CompanyStatus.SUSPENDED, ct) is not null
                ? "COMPANY_SUSPENDED" : null;
        if (deferredBy is not null)
        {
            // The money is kept by Billing; the term stays PENDING and starts when the association restores the
            // member or the platform restores the company, whichever suspension holds it.
            if (await store.FindAsync<MembershipHistory>(x => x.MembershipId == member.MembershipId && x.EventType == DeferredEvent
                    && x.OccurredAt >= term.CreatedAt, ct) is null)
                store.Add(MembershipBillingRules.History(member, DeferredEvent, member.Status, null, clock.GetUtcNow(), deferredBy));
            return null;
        }
        return await ActivateAsync(member, term, current.InvoiceId, source, ct);
    }

    private const string DeferredEvent = "PACKAGE_PAID_ACTIVATION_DEFERRED";

    /// <summary>Starts every package term of the company that Billing reports as paid but that is still pending,
    /// i.e. paid while the company was suspended. Billing failures propagate so the caller's transaction rolls back.</summary>
    public async Task<int> ActivateDeferredAsync(Guid companyId, CancellationToken ct)
    {
        var members = (await store.ListAsync<Membership>(x => x.CompanyId == companyId, ct)).ToDictionary(x => x.MembershipId);
        var ids = members.Keys.ToArray();
        var pending = await store.ListAsync<MembershipPackageSubscription>(x => ids.Contains(x.MembershipId) && x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null, ct);
        var activated = 0;
        foreach (var candidate in pending.OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId))
        {
            var member = await store.LockMembershipAsync(candidate.MembershipId, members[candidate.MembershipId].TenantId, ct);
            var term = await store.LockPackageSubscriptionAsync(candidate.SubscriptionId, ct) ?? candidate;
            if (member is null || term.Status != PackageSubscriptionStatus.PENDING || member.Status is MembershipStatus.CANCELLED or MembershipStatus.SUSPENDED) continue;
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct);
            if (current is null || current.InvoiceId != term.BillingInvoiceId || current.SourceType != "MEMBERSHIP_FEE"
                || current.PayerType != "COMPANY" || current.PayerId != member.CompanyId || current.PayeeId != member.TenantId) continue;
            if (current.Status == "VOID") { Void(member, term, current.InvoiceId); continue; }
            if (current.Status != "PAID") continue;
            if (await ActivateAsync(member, term, current.InvoiceId, "DEFERRED_BILLING_PAID", ct) is null) activated++;
        }
        return activated;
    }

    /// <summary>Pending terms of one membership that Billing reports as paid: money received while activation was deferred.</summary>
    public async Task<IReadOnlyList<MembershipPackageSubscription>> PaidPendingAsync(Membership member, CancellationToken ct)
    {
        var pending = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == member.MembershipId
            && x.Status == PackageSubscriptionStatus.PENDING && x.BillingInvoiceId != null, ct);
        var paid = new List<MembershipPackageSubscription>();
        foreach (var term in pending.OrderBy(x => x.CreatedAt).ThenBy(x => x.SubscriptionId))
        {
            var current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct);
            if (current is { Status: "PAID", SourceType: "MEMBERSHIP_FEE", PayerType: "COMPANY" } && current.InvoiceId == term.BillingInvoiceId
                && current.PayerId == member.CompanyId && current.PayeeId == member.TenantId) paid.Add(term);
        }
        return paid;
    }

    /// <summary>Starts the paid terms of a membership the association has just restored. The caller holds the membership
    /// lock; a company the platform still suspends keeps them waiting for its own restore.</summary>
    public async Task<int> ActivateDeferredAsync(Membership member, IReadOnlyList<MembershipPackageSubscription> paid, CancellationToken ct)
    {
        if (paid.Count == 0 || member.Status is MembershipStatus.CANCELLED or MembershipStatus.SUSPENDED) return 0;
        if (await store.FindAsync<Company>(x => x.CompanyId == member.CompanyId && x.Status == CompanyStatus.SUSPENDED, ct) is not null) return 0;
        var activated = 0;
        foreach (var candidate in paid)
        {
            var term = await store.LockPackageSubscriptionAsync(candidate.SubscriptionId, ct) ?? candidate;
            if (term.Status != PackageSubscriptionStatus.PENDING || term.BillingInvoiceId is not { } invoice) continue;
            if (await ActivateAsync(member, term, invoice, "DEFERRED_BILLING_PAID", ct) is null) activated++;
        }
        return activated;
    }

    private void Void(Membership member, MembershipPackageSubscription term, Guid invoiceId)
    {
        var wasPending = term.Status == PackageSubscriptionStatus.PENDING;
        term.Status = PackageSubscriptionStatus.VOID;
        if (member.Status == MembershipStatus.PENDING_FEE && member.BillingInvoiceId == invoiceId)
        { member.BillingInvoiceId = null; member.UpdatedAt = clock.GetUtcNow(); store.Touch(member); }
        if (wasPending)
            store.Add(MembershipBillingRules.History(member, "PACKAGE_VOID", member.Status, null, clock.GetUtcNow(), PackageVoidReasons.BillingVoid));
    }

    private async Task<string?> ActivateAsync(Membership member, MembershipPackageSubscription term, Guid invoiceId, string source, CancellationToken ct)
    {
        var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct);
        if (offer is null) return "PACKAGE_VERSION_MISSING";
        var now = clock.GetUtcNow();
        if (term.Operation == MembershipPackageOperation.CHANGE_PLAN)
        {
            term.BillingInvoiceId = invoiceId;
            await MembershipPackageTransitions.ApplyNowAsync(store, member, term, offer, now, source, ct);
            return null;
        }
        // Explicit renewals keep the period agreed at purchase, like Platform subscriptions.
        // Legacy generic purchases retain their original activation-on-payment behavior.
        var referenceTime = term.Operation == MembershipPackageOperation.RENEW ? term.CreatedAt : now;
        var start = member.EndsAt is { } end && end > referenceTime ? end : referenceTime;
        term.StartsAt = start; term.EndsAt = PackageTermRules.End(start, offer.BillingCycle); term.Status = PackageSubscriptionStatus.PAID;
        var from = member.Status;
        if (start > now && member.Status == MembershipStatus.ACTIVE)
        {
            // Payment extends continuous membership coverage, but it cannot
            // switch the package or current invoice before the next term starts.
            member.EndsAt = term.EndsAt; member.UpdatedAt = now; store.Touch(member);
            store.Add(MembershipBillingRules.History(member, "PACKAGE_PAID", from, null, now, "PREPAID_NEXT_TERM"));
            return null;
        }
        member.Status = MembershipStatus.ACTIVE; member.PackageId = offer.PackageId;
        member.StartsAt ??= start; member.EndsAt = term.EndsAt; member.ActivatedAt ??= now;
        member.BillingInvoiceId = invoiceId; member.UpdatedAt = now; store.Touch(member);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_PAID", from, null, now, source));
        store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1",
            new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, term.SubscriptionId, term.PackageVersionId, member.EndsAt }, now));
        return null;
    }

    /// <summary>Applies a previously verified paid term at its persisted start,
    /// without another charge or extending the term when this operation is retried.</summary>
    public Task<bool> AdvanceScheduledAsync(Guid membershipId, Guid tenantId, CancellationToken ct) =>
        store.SerializedAsync(tenantId, async () =>
        {
            var member = await store.LockMembershipAsync(membershipId, tenantId, ct);
            if (member?.Status != MembershipStatus.ACTIVE) return false;
            var now = clock.GetUtcNow();
            var terms = await store.ListAsync<MembershipPackageSubscription>(x => x.MembershipId == membershipId
                && x.Status == PackageSubscriptionStatus.PAID && x.ReplacedAt == null && x.StartsAt <= now && x.EndsAt > now && x.BillingInvoiceId != null, ct);
            var term = terms.OrderByDescending(x => x.StartsAt).ThenBy(x => x.SubscriptionId).FirstOrDefault();
            if (term is null || member.BillingInvoiceId == term.BillingInvoiceId) return false;
            var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct)
                ?? throw new BusinessException(409, "PACKAGE_VERSION_MISSING");
            member.PackageId = offer.PackageId; member.BillingInvoiceId = term.BillingInvoiceId;
            member.UpdatedAt = now; store.Touch(member);
            store.Add(MembershipBillingRules.History(member, "PACKAGE_TERM_STARTED", member.Status, null, now, "PREPAID_NEXT_TERM"));
            store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1",
                new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, term.SubscriptionId, term.PackageVersionId, member.EndsAt }, now));
            await store.SaveAsync(ct);
            return true;
        }, ct);
}
