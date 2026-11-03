using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;
using System.Text.Json.Serialization;
using System.Text.Json;
using MediatR;

using BizConnect.CompanyMembership.Application.Common;
using BizConnect.CompanyMembership.Application.Features.MembershipBilling;
using BizConnect.CompanyMembership.Application.IntegrationEvents;
namespace BizConnect.CompanyMembership.Application.Features.MembershipBilling.Commands.BillingIssuedHandle;
public sealed class BillingIssuedHandleCommandHandler(BillingInvoiceIssuedHandlerActions actions, ICompanyDataStore store, IBillingMembershipFeeClient billing, TimeProvider clock) : IRequestHandler<BillingIssuedHandleCommand, BillingEventResult>
{
    public Task<BillingEventResult> Handle(BillingIssuedHandleCommand request, CancellationToken ct)
    {
        var message = request.message;
        return store.SerializedAsync<BillingEventResult>(message.EventId, async () =>
        {
            Rules.Require(message.EventId != Guid.Empty && message.EventType == BillingInvoiceIssuedHandlerActions.EventType && message.PayloadVersion == 1, 400, "INVALID_INVOICE_ISSUED_EVENT");
            var payload = JsonSerializer.Deserialize<MembershipInvoiceIssuedV1>(message.Payload, BillingInvoiceIssuedHandlerActions.Json) ?? throw new BusinessException(400, "INVALID_INVOICE_ISSUED_EVENT");
            Rules.Require(payload.InvoiceId != Guid.Empty && payload.TenantId != Guid.Empty && payload.CompanyId != Guid.Empty && payload.MembershipFeeObligationId != Guid.Empty && payload.Status == "ISSUED" && payload.TotalAmount >= 0 && payload.InvoiceNumber is { Length: > 0 and <= 100 } && payload.IssuedAt.Offset == TimeSpan.Zero && payload.IssuedAt != default && payload.IssuedAt <= clock.GetUtcNow().AddSeconds(30) && MembershipBillingRules.SamePersistedInstant(payload.IssuedAt, message.OccurredAt), 400, "INVALID_INVOICE_ISSUED_EVENT");
            var safe = JsonSerializer.Serialize(payload, BillingInvoiceIssuedHandlerActions.Json);
            var existing = await store.FindAsync<InboxMessage>(x => x.EventId == message.EventId, ct);
            if (existing is not null)
                return existing.EventType == BillingInvoiceIssuedHandlerActions.EventType && existing.ProducerService == "billing-payment-service" && existing.Payload == safe && existing.Status == InboxStatus.PROCESSED ? new(true, true, null) : new(false, true, "EVENT_ID_CONFLICT");
            var current = await billing.FindBySourceAsync(payload.TenantId, payload.MembershipFeeObligationId, ct);
            Rules.Require(current is not null && current.InvoiceId == payload.InvoiceId && current.SourceId == payload.MembershipFeeObligationId && current.TenantId == payload.TenantId && current.SourceType == "MEMBERSHIP_FEE" && current.PayerType == "COMPANY" && current.PayerId == payload.CompanyId && current.PayeeType == "TENANT" && current.PayeeId == payload.TenantId && current.DueAt == payload.DueAt && current.Status is "ISSUED" or "PAID" or "VOID", 409, "BILLING_EVENT_CORRELATION_MISMATCH");
            store.Add(new InboxMessage { EventId = message.EventId, EventType = BillingInvoiceIssuedHandlerActions.EventType, ProducerService = "billing-payment-service", AggregateType = "Invoice", AggregateId = payload.InvoiceId, PayloadVersion = 1, Payload = safe, OccurredAt = message.OccurredAt, ReceivedAt = clock.GetUtcNow(), ProcessedAt = clock.GetUtcNow(), Status = InboxStatus.PROCESSED });
            // Payment/status consumer and reconciliation remain the only paths that change membership entitlements.
            await store.SaveAsync(ct);
            return new(true, false, null);
        }, ct);
    }
}
