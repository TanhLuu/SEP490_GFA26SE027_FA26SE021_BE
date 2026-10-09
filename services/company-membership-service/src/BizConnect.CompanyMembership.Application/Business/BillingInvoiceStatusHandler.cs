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
                var member = await store.FindAsync<Membership>(x => x.SourceId == payload!.SourceId && x.TenantId == payload.TenantId && x.CompanyId == payload.PayerId, ct);
                if (member is null) error = "BILLING_EVENT_CORRELATION_MISMATCH";
                else
                {
                    member = await store.LockMembershipAsync(member.MembershipId, payload!.TenantId, ct);
                    var app = await store.FindAsync<MembershipApplication>(x => x.ApplicationId == payload.SourceId && x.TenantId == payload.TenantId && x.CompanyId == payload.PayerId, ct);
                    if (member!.BillingInvoiceId != payload.InvoiceId || member.TenantId != payload.PayeeId ||
                        app?.Status != MembershipApplicationStatus.APPROVED || app.ApprovedTierId != member.TierId)
                        error = "BILLING_EVENT_CORRELATION_MISMATCH";
                    else if (payload.OccurredAt < member.CreatedAt || payload.OccurredAt > clock.GetUtcNow().AddSeconds(30))
                        error = "BILLING_EVENT_STALE_OR_FUTURE";
                    else if (payload.ToStatus == "PAID" && member.Status == MembershipStatus.PENDING_FEE)
                    {
                        // A delayed PAID event cannot activate after the authoritative invoice was reversed.
                        BillingInvoiceReference? current = null;
                        try { current = await billing.FindBySourceAsync(member.TenantId, member.SourceId!.Value, ct); }
                        catch (BusinessException failure) { error = failure.Code; }
                        if (error is null && (current?.Status != "PAID" || current.InvoiceId != member.BillingInvoiceId ||
                            current.TenantId != member.TenantId || current.SourceType != "MEMBERSHIP_FEE" || current.SourceId != member.SourceId ||
                            current.PayerType != "COMPANY" || current.PayerId != member.CompanyId || current.PayeeType != "TENANT" || current.PayeeId != member.TenantId))
                            error = "BILLING_CURRENT_PAID_EVIDENCE_REQUIRED";
                        if (error is null)
                        {
                        var now = clock.GetUtcNow(); var from = member.Status;
                        member.Status = MembershipStatus.ACTIVE; member.StartsAt ??= now; member.ActivatedAt ??= now;
                        member.UpdatedAt = now; store.Touch(member);
                        store.Add(MembershipBillingRules.History(member, "ACTIVATED", from, null, now, "VERIFIED_BILLING_PAID"));
                        store.Add(MembershipBillingRules.Fact(member, "company.membership.activated.v1",
                            new { member.MembershipId, member.TenantId, member.CompanyId }, now));
                    }
                    }
                    // Non-PAID, refund and already active events never force cancellation/reactivation.
                }
            }
            inbox.Status = error is null ? InboxStatus.PROCESSED : InboxStatus.FAILED;
            inbox.LastError = error; inbox.ProcessedAt = error is null ? clock.GetUtcNow() : null;
            await store.SaveAsync(ct);
            return new(error is null, false, error);
        }, ct);
    }
}
