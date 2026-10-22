using System.Text.Json;
using System.Text.Json.Serialization;
using BizConnect.CompanyMembership.Domain.Entities;
using BizConnect.CompanyMembership.Domain.Enums;

namespace BizConnect.CompanyMembership.Application.Business;

public sealed record MembershipInvoiceIssuedV1(Guid InvoiceId, string InvoiceNumber, Guid MembershipFeeObligationId,
    Guid TenantId, Guid CompanyId, decimal TotalAmount, string Status, DateTimeOffset IssuedAt, DateTimeOffset? DueAt);

/// <summary>Durable receipt of the issued invoice, independently verified with Billing. Issuance is never proof of payment.</summary>
public sealed class BillingInvoiceIssuedHandler(ICompanyStore store, IBillingMembershipFeeClient billing, TimeProvider clock)
{
    public const string EventType = "billing.membership_fee.invoice_issued.v1";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow };

    public Task<BillingEventResult> HandleAsync(BillingInvoiceEvent message, CancellationToken ct) =>
        store.SerializedAsync<BillingEventResult>(message.EventId, async () =>
        {
            Rules.Require(message.EventId != Guid.Empty && message.EventType == EventType && message.PayloadVersion == 1,
                400,"INVALID_INVOICE_ISSUED_EVENT");
            var payload = JsonSerializer.Deserialize<MembershipInvoiceIssuedV1>(message.Payload, Json)
                ?? throw new BusinessException(400,"INVALID_INVOICE_ISSUED_EVENT");
            Rules.Require(payload.InvoiceId != Guid.Empty && payload.TenantId != Guid.Empty && payload.CompanyId != Guid.Empty &&
                payload.MembershipFeeObligationId != Guid.Empty && payload.Status == "ISSUED" && payload.TotalAmount >= 0 &&
                payload.InvoiceNumber is { Length: > 0 and <= 100 } && payload.IssuedAt.Offset == TimeSpan.Zero &&
                payload.IssuedAt != default && payload.IssuedAt <= clock.GetUtcNow().AddSeconds(30) &&
                MembershipBillingRules.SamePersistedInstant(payload.IssuedAt,message.OccurredAt),400,"INVALID_INVOICE_ISSUED_EVENT");
            var safe = JsonSerializer.Serialize(payload,Json);
            var existing = await store.FindAsync<InboxMessage>(x=>x.EventId==message.EventId,ct);
            if (existing is not null)
                return existing.EventType==EventType && existing.ProducerService=="billing-payment-service" && existing.Payload==safe
                    && existing.Status==InboxStatus.PROCESSED ? new(true,true,null) : new(false,true,"EVENT_ID_CONFLICT");
            var current = await billing.FindBySourceAsync(payload.TenantId,payload.MembershipFeeObligationId,ct);
            Rules.Require(current is not null && current.InvoiceId==payload.InvoiceId && current.SourceId==payload.MembershipFeeObligationId &&
                current.TenantId==payload.TenantId && current.SourceType=="MEMBERSHIP_FEE" && current.PayerType=="COMPANY" &&
                current.PayerId==payload.CompanyId && current.PayeeType=="TENANT" && current.PayeeId==payload.TenantId &&
                current.DueAt==payload.DueAt && current.Status is "ISSUED" or "PAID" or "VOID",409,"BILLING_EVENT_CORRELATION_MISMATCH");
            store.Add(new InboxMessage { EventId=message.EventId, EventType=EventType, ProducerService="billing-payment-service",
                AggregateType="Invoice", AggregateId=payload.InvoiceId, PayloadVersion=1, Payload=safe,
                OccurredAt=message.OccurredAt, ReceivedAt=clock.GetUtcNow(), ProcessedAt=clock.GetUtcNow(), Status=InboxStatus.PROCESSED });
            // Payment/status consumer and reconciliation remain the only paths that change membership entitlements.
            await store.SaveAsync(ct);
            return new(true,false,null);
        },ct);
}
