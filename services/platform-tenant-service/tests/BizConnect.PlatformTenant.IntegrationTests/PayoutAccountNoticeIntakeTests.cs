using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Messaging;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

/// <summary>Billing's receiving-account review event becomes exactly one in-app notice, recorded with its inbox row.</summary>
public sealed class PayoutAccountNoticeIntakeTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    private static BillingInvoiceEnvelope Envelope(Guid account, Guid tenant, string action = "SUBMITTED", string last4 = "6789") => new(
        Guid.NewGuid(), BillingInvoiceEnvelope.PayoutType, 1, DateTimeOffset.UtcNow.AddSeconds(-1), "billing-payment-service", "PayoutAccount", account,
        JsonSerializer.SerializeToElement(new { payoutAccountId = account, tenantId = tenant, action, bankName = "Vietcombank", accountLast4 = last4, occurredAt = DateTimeOffset.UtcNow }));

    private async Task ProcessAsync(BillingInvoiceEnvelope envelope)
    {
        await using var db = fixture.Open();
        await new BillingInvoiceEvents(db, null!, null!, TimeProvider.System).ProcessAsync(envelope, default);
    }

    [Fact(DisplayName = "IT-PLATFORM-011: Billing payout review event queues one notice with a processed inbox row; replay and bad payloads add nothing")]
    public async Task Payout_review_event_is_queued_once()
    {
        var (account, tenant) = (Guid.NewGuid(), Guid.NewGuid());
        var envelope = Envelope(account, tenant);

        await ProcessAsync(envelope);
        await ProcessAsync(envelope);

        await using (var db = fixture.Open())
        {
            var notice = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.AggregateId == account);
            Assert.Equal((PayoutAccountNotice.EventType, OutboxMessageStatus.PENDING), (notice.EventType, notice.Status));
            var fact = JsonSerializer.Deserialize<PayoutAccountNotice.Fact>(notice.Payload, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.Equal((tenant, "SUBMITTED", "6789"), (fact.TenantId, fact.Action, fact.AccountLast4));
            Assert.Equal(InboxMessageStatus.PROCESSED, (await db.InboxMessages.AsNoTracking().SingleAsync(m => m.EventId == envelope.EventId)).Status);
        }

        var other = Guid.NewGuid();
        await Assert.ThrowsAsync<ApplicationValidationException>(() => ProcessAsync(Envelope(other, tenant, action: "DELETED")));
        await Assert.ThrowsAsync<ApplicationValidationException>(() => ProcessAsync(Envelope(other, tenant, last4: "0123456789")));
        await using var check = fixture.Open();
        Assert.False(await check.OutboxMessages.AnyAsync(m => m.AggregateId == other));
    }
}
