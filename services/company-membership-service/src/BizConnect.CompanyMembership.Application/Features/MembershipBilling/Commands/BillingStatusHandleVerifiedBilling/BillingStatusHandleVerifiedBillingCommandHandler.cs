using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingStatusHandleVerifiedBilling;
public sealed class BillingStatusHandleVerifiedBillingCommandHandler(BillingInvoiceStatusHandlerActions actions, ICompanyDataStore store, TimeProvider clock, IBillingMembershipFeeClient billing) : IRequestHandler<BillingStatusHandleVerifiedBillingCommand, BillingEventResult>
{
    public Task<BillingEventResult> Handle(BillingStatusHandleVerifiedBillingCommand request, CancellationToken ct)
    {
        var message = request.message;
        var expectedRetryCount = request.expectedRetryCount;
        Rules.Require(message.EventId != Guid.Empty, 400, "INVALID_EVENT_ID");
        return store.SerializedAsync<BillingEventResult>(message.EventId, async () =>
        {
            InvoiceStatusChangedV1? payload = null;
            var error = message.EventType != MembershipBillingRules.StatusChanged ? "UNSUPPORTED_EVENT_TYPE" : message.PayloadVersion != 1 ? "UNSUPPORTED_PAYLOAD_VERSION" : null;
            if (error is null)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(message.Payload) || message.Payload.Length > 16384)
                        throw new JsonException();
                    payload = JsonSerializer.Deserialize<InvoiceStatusChangedV1>(message.Payload, BillingInvoiceStatusHandlerActions.Json);
                }
                catch (JsonException)
                {
                    error = "INVALID_EVENT_PAYLOAD";
                }

                if (error is null && (payload is null || payload.InvoiceId == Guid.Empty || payload.SourceId == Guid.Empty || payload.TenantId == Guid.Empty || payload.PayerId == Guid.Empty || payload.PayeeId is null))
                    error = "INVALID_EVENT_PAYLOAD";
                if (error is null && (payload!.PayeeId == Guid.Empty || payload.OccurredAt == default || payload.OccurredAt.Offset != TimeSpan.Zero || !MembershipBillingRules.SamePersistedInstant(message.OccurredAt, payload.OccurredAt) || !MembershipBillingRules.InvoiceStatus(payload.FromStatus) || !MembershipBillingRules.InvoiceStatus(payload.ToStatus)))
                    error = "INVALID_EVENT_PAYLOAD";
                if (error is null && (payload!.SourceType != "MEMBERSHIP_FEE" || payload.PayerType != "COMPANY" || payload.PayeeType != "TENANT"))
                    error = "BILLING_EVENT_CORRELATION_MISMATCH";
            }

            // Invalid/unrecognized input is not retained wholesale in JSON or diagnostics.
            var safePayload = error is null ? JsonSerializer.Serialize(payload, BillingInvoiceStatusHandlerActions.Json) : "{}";
            var inbox = await store.FindAsync<InboxMessage>(x => x.EventId == message.EventId, ct);
            // Compare under the existing advisory transaction lock: concurrent retry workers
            // cannot consume the same retry slot or defeat durable backoff.
            if (expectedRetryCount is not null && (inbox is null || inbox.Status != InboxStatus.FAILED || inbox.RetryCount != expectedRetryCount || inbox.RetryCount >= 8))
                return new(false, true, "RETRY_ALREADY_CLAIMED");
            if (inbox is not null && inbox.Status == InboxStatus.PROCESSED)
            {
                var original = JsonSerializer.Deserialize<InvoiceStatusChangedV1>(inbox.Payload, BillingInvoiceStatusHandlerActions.Json);
                return error is null && original == payload ? new(true, true, null) : new(false, true, "EVENT_ID_CONFLICT");
            }

            if (inbox is null)
            {
                inbox = new InboxMessage
                {
                    EventId = message.EventId,
                    EventType = MembershipBillingRules.StatusChanged,
                    ProducerService = "billing-payment-service",
                    AggregateType = "Invoice",
                    AggregateId = payload?.InvoiceId,
                    PayloadVersion = 1,
                    Payload = safePayload,
                    OccurredAt = payload?.OccurredAt.ToUniversalTime() ?? clock.GetUtcNow(),
                    ReceivedAt = clock.GetUtcNow(),
                    Status = InboxStatus.PENDING
                };
                store.Add(inbox);
            }
            else
            {
                // A failed correlation may be retried after invoice provisioning commits; do not
                // accept changed material facts under an already retained event identity.
                if (inbox.Payload != "{}" && (error is not null || JsonSerializer.Deserialize<InvoiceStatusChangedV1>(inbox.Payload, BillingInvoiceStatusHandlerActions.Json) != payload))
                    return new(false, true, "EVENT_ID_CONFLICT");
                inbox.RetryCount++;
                inbox.Payload = safePayload;
            }

            if (error is null)
            {
                var term = await store.FindAsync<MembershipPackageSubscription>(x => x.SubscriptionId == payload!.SourceId, ct);
                if (term is not null)
                    error = await actions.ApplyPackagePaymentAsync(term, payload!, ct);
                else
                    error = "BILLING_EVENT_CORRELATION_MISMATCH";
            }

            inbox.Status = error is null ? InboxStatus.PROCESSED : InboxStatus.FAILED;
            inbox.LastError = error;
            inbox.ProcessedAt = error is null ? clock.GetUtcNow() : null;
            await store.SaveAsync(ct);
            return new(error is null, false, error);
        }, ct);
    }
}
