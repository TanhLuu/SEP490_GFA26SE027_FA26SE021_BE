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
        if (term.Status != "PENDING") return null; // Another PAID event cannot append a second period.
        BillingInvoiceReference? current;
        try { current = await billing.FindBySourceAsync(member.TenantId, term.SubscriptionId, ct); }
        catch (BusinessException failure) { return failure.Code; }
        if (current is null || current.InvoiceId != payload.InvoiceId || current.SourceId != term.SubscriptionId ||
            current.TenantId != member.TenantId || current.PayerId != member.CompanyId || current.PayeeId != member.TenantId ||
            current.SourceType != "MEMBERSHIP_FEE" || current.PayerType != "COMPANY" || current.PayeeType != "TENANT")
            return "BILLING_CURRENT_PAID_EVIDENCE_REQUIRED";
        if (payload.ToStatus == "VOID" && current.Status == "VOID") { term.Status = "VOID"; return null; }
        if (payload.ToStatus != "PAID") return null;
        if (current.Status != "PAID") return "BILLING_CURRENT_PAID_EVIDENCE_REQUIRED";
        if (member.Status is MembershipStatus.CANCELLED or MembershipStatus.SUSPENDED) return "MEMBERSHIP_PAYMENT_ACTIVATION_NOT_ALLOWED";
        var offer = await store.FindAsync<MembershipPackageVersion>(x => x.PackageVersionId == term.PackageVersionId, ct);
        if (offer is null) return "PACKAGE_VERSION_MISSING";
        var now = clock.GetUtcNow();
        var start = member.EndsAt is { } end && end > now ? end : now;
        term.StartsAt = start; term.EndsAt = PackageTermRules.End(start, offer.BillingCycle); term.Status = "PAID";
        var from = member.Status;
        member.Status = MembershipStatus.ACTIVE; member.PackageId = offer.PackageId;
        member.StartsAt ??= start; member.EndsAt = term.EndsAt; member.ActivatedAt ??= now;
        member.BillingInvoiceId = payload.InvoiceId; member.UpdatedAt = now; store.Touch(member);
        store.Add(MembershipBillingRules.History(member, "PACKAGE_PAID", from, null, now, "VERIFIED_BILLING_PAID"));
        store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1",
            new { member.MembershipId, member.TenantId, member.CompanyId, member.PackageId, term.SubscriptionId, term.PackageVersionId, member.EndsAt }, now));
        return null;
    }
}
