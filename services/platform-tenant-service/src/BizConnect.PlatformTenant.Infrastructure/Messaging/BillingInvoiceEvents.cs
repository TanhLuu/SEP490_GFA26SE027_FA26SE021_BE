
using Microsoft.EntityFrameworkCore;

using BizConnect.PlatformTenant.Application.Common;
using System.Text.Json;
using System.Text.Json.Nodes;

using BizConnect.PlatformTenant.Application.Features.IntegrationEvents;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;

using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.External;

using BizConnect.PlatformTenant.Infrastructure.Persistence;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;

namespace BizConnect.PlatformTenant.Infrastructure.Messaging;

// Only the authenticated broker adapter and its durable retry invoke this boundary.
public sealed class BillingInvoiceEvents(PlatformTenantDbContext db, PlatformMachineClient billing, MediatR.ISender mediator, TimeProvider clock, ISubscriptionInvoiceSynchronization? synchronization = null) : IBillingInboxTransport
{
    Task IBillingInboxTransport.ProcessAsync(string payload, CancellationToken ct) => ProcessAsync(JsonSerializer.Deserialize<BillingInvoiceEnvelope>(payload, BillingInvoiceEnvelope.Json)!, ct);
    Task IBillingInboxTransport.RecordRetryAsync(string payload, CancellationToken ct) => RecordRetryAsync(JsonSerializer.Deserialize<BillingInvoiceEnvelope>(payload, BillingInvoiceEnvelope.Json)!, ct);
    /// <param name="operatorAttempt">A person asked for it, so the limit of automatic attempts does not apply and an event
    /// somebody else has just handled is an answer they must see.</param>
    public async Task ProcessAsync(BillingInvoiceEnvelope envelope, CancellationToken ct, bool operatorAttempt = false)
    {
        if (!envelope.Valid())
            throw new ApplicationValidationException("Invalid Billing envelope.");
        if (envelope.EventType == BillingInvoiceEnvelope.PayoutType)
        {
            await PayoutNoticeAsync(envelope, ct);
            return;
        }
        var payload = envelope.Payload;
        if (payload.GetProperty("sourceType").GetString() != "PLATFORM_SUBSCRIPTION")
            return;
        var subscriptionId = payload.GetProperty("sourceId").GetGuid();
        var tenantId = payload.GetProperty("tenantId").GetGuid();
        var invoiceId = payload.GetProperty("invoiceId").GetGuid();
        if (invoiceId != envelope.AggregateId || subscriptionId == Guid.Empty || tenantId == Guid.Empty)
            throw new ApplicationValidationException("Invalid Billing source correlation.");
        var raw = JsonSerializer.Serialize(envelope, BillingInvoiceEnvelope.Json);
        await using var lease = await BillingInboxLease.AcquireAsync(db, envelope.EventId, ct);
        var seen = await db.InboxMessages.AsNoTracking().SingleOrDefaultAsync(x => x.EventId == envelope.EventId, ct);
        if (seen is not null)
        {
            if (seen.EventType != envelope.EventType || seen.ProducerService != envelope.ProducerService || !JsonNode.DeepEquals(JsonNode.Parse(seen.Payload), JsonNode.Parse(raw)))
                throw new ConflictException("Event integrity violation.");
            // Money settled outside the system never reaches the package, whoever asks again.
            if (seen.Status == InboxMessageStatus.PROCESSED || UnappliedPaymentStore.IsSettled(seen))
            {
                if (operatorAttempt)
                    throw UnappliedPaymentStore.AlreadyHandled();
                return;
            }

            if (seen.RetryCount >= UnappliedPaymentStore.NoAutomaticRetry && !operatorAttempt)
                throw new ConflictException("Event requires operator recovery.");
        }

        if (payload.GetProperty("toStatus").GetString() == "VOID")
        {
            if (synchronization is null)
                throw new ServiceUnavailableException("Subscription synchronization is unavailable.");
            await synchronization.SynchronizeAsync(tenantId, subscriptionId, invoiceId, ct);
            await IgnoreAsync(envelope, raw, ct);
            return;
        }

        if (payload.GetProperty("toStatus").GetString() != "PAID")
        {
            await IgnoreAsync(envelope, raw, ct);
            return;
        }

        var subscription = await db.TenantSubscriptions.AsNoTracking().Include(x => x.PlanVersion).SingleOrDefaultAsync(x => x.SubscriptionId == subscriptionId && x.TenantId == tenantId, ct) ?? throw new ConflictException("Billing subscription is not owned by the correlated Tenant.");
        var detail = await billing.SendAsync("Billing", HttpMethod.Get, $"api/internal/billing/platform-subscription-invoices/by-source/{subscriptionId:D}?tenantId={tenantId:D}", tenantId, "billing.platform-subscription.read", null, ct);
        var invoice = detail.GetProperty("invoice");
        if (invoice.GetProperty("invoiceId").GetGuid() != invoiceId || invoice.GetProperty("sourceId").GetGuid() != subscriptionId || invoice.GetProperty("sourceType").GetString() != "PLATFORM_SUBSCRIPTION" || invoice.GetProperty("tenantId").GetGuid() != tenantId || invoice.GetProperty("payerType").GetString() != "TENANT" || invoice.GetProperty("payerId").GetGuid() != tenantId || invoice.GetProperty("payeeType").GetString() != "PLATFORM" || invoice.GetProperty("payeeId").ValueKind != JsonValueKind.Null || invoice.GetProperty("totalAmount").GetDecimal() != subscription.PlanVersion.PriceAmount)
            throw new ConflictException("Billing invoice does not match the immutable Platform source.");
        // A late historical PAID event cannot reactivate a currently void/unpaid source.
        if (invoice.GetProperty("status").GetString() != "PAID" || invoice.GetProperty("paidAmount").GetDecimal() < invoice.GetProperty("totalAmount").GetDecimal())
        {
            await IgnoreAsync(envelope, raw, ct);
            return;
        }

        var payment = new PlatformSubscriptionPaymentVerified(envelope.EventId, invoiceId, tenantId, subscriptionId, envelope.OccurredAt, envelope.OccurredAt, null, envelope.EventType, envelope.ProducerService, envelope.AggregateId);
        await mediator.Send(new BizConnect.PlatformTenant.Application.Features.TenantProvisioning.Commands.ProcessVerifiedPayment.ProcessVerifiedPaymentCommand(payment, raw, clock.GetUtcNow()), ct);
    }

    /// <summary>Queues the in-app notice and records the Billing event as processed in one save; replays add nothing.</summary>
    private async Task PayoutNoticeAsync(BillingInvoiceEnvelope envelope, CancellationToken ct)
    {
        var payload = envelope.Payload;
        var fact = new PayoutAccountNotice.Fact(payload.GetProperty("tenantId").GetGuid(), payload.GetProperty("payoutAccountId").GetGuid(),
            payload.GetProperty("action").GetString() ?? "", Text(payload, "bankName"), Text(payload, "accountLast4"));
        if (!PayoutAccountNotice.Valid(fact) || fact.PayoutAccountId != envelope.AggregateId)
            throw new ApplicationValidationException("Invalid Billing payout correlation.");
        var raw = JsonSerializer.Serialize(envelope, BillingInvoiceEnvelope.Json);
        var seen = await db.InboxMessages.AsNoTracking().SingleOrDefaultAsync(x => x.EventId == envelope.EventId, ct);
        if (seen is not null)
        {
            if (seen.EventType != envelope.EventType || !JsonNode.DeepEquals(JsonNode.Parse(seen.Payload), JsonNode.Parse(raw)))
                throw new ConflictException("Event integrity violation.");
            if (seen.Status == InboxMessageStatus.PROCESSED)
                return;
        }
        db.OutboxMessages.Add(OutboxMessageRules.Create(envelope.EventId, PayoutAccountNotice.EventType, "PayoutAccount", fact.PayoutAccountId, 1,
            JsonSerializer.Serialize(fact, new JsonSerializerOptions(JsonSerializerDefaults.Web)), clock.GetUtcNow()));
        await IgnoreAsync(envelope, raw, ct);
    }

    private static string? Text(JsonElement payload, string name) =>
        payload.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private async Task IgnoreAsync(BillingInvoiceEnvelope envelope, string raw, CancellationToken ct)
    {
        var row = await db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == envelope.EventId, ct);
        if (row is null)
        {
            row = InboxMessageRules.Receive(envelope.EventId, envelope.EventType, envelope.ProducerService, envelope.AggregateType, envelope.AggregateId, 1, raw, envelope.OccurredAt, clock.GetUtcNow());
            db.InboxMessages.Add(row);
        }

        row.MarkProcessed(clock.GetUtcNow());
        await db.SaveChangesAsync(ct);
    }

    public async Task RecordRetryAsync(BillingInvoiceEnvelope envelope, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var lease = await BillingInboxLease.AcquireAsync(db, envelope.EventId, ct);
        var row = await db.InboxMessages.SingleOrDefaultAsync(x => x.EventId == envelope.EventId, ct);
        var raw = JsonSerializer.Serialize(envelope, BillingInvoiceEnvelope.Json);
        if (row is null)
        {
            row = InboxMessageRules.Receive(envelope.EventId, envelope.EventType, envelope.ProducerService, envelope.AggregateType, envelope.AggregateId, 1, raw, envelope.OccurredAt, clock.GetUtcNow());
            db.InboxMessages.Add(row);
        }

        if (row.Status == InboxMessageStatus.PROCESSED || UnappliedPaymentStore.IsSettled(row))
            return;
        if (!JsonNode.DeepEquals(JsonNode.Parse(row.Payload), JsonNode.Parse(raw)))
            throw new ConflictException("Event integrity violation.");
        row.MarkFailed(JsonSerializer.Serialize(new { code = UnappliedPaymentStore.Deferred, nextAttemptAt = clock.GetUtcNow().AddSeconds(Math.Min(300, 2 * Math.Pow(2, Math.Min(row.RetryCount, 8)))) }));
        await db.SaveChangesAsync(ct);
    }
}
