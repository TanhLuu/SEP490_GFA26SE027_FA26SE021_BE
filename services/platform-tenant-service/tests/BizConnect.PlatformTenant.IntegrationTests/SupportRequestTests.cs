using System.Text.Json;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Application.Features.SupportNotifications;
using BizConnect.PlatformTenant.Application.Features.SupportRequests;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Domain.Rules;
using BizConnect.PlatformTenant.Infrastructure.Messaging;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

// Feature 7 "Support requests and association records" of the Test Report.
public sealed class SupportRequestTests(PlatformDatabase fixture) : IClassFixture<PlatformDatabase>
{
    private static Task<SupportRequestResponse> ApplyAsync(BizConnect.PlatformTenant.Infrastructure.Persistence.PlatformTenantDbContext db, Guid id, Guid actor, string role, string action, SupportReplyInput input, DateTimeOffset now)
    {
        var store = new SupportConversationStore(db);
        return new SupportRequestsActions(store, store, store, null!, null!, null!, null!)
            .ApplySupportActionAsync(null, id, actor, role, action, input, now, default);
    }

    [Fact(DisplayName = "IT-PLATFORM-001: Replaying the same reply adds nothing; a changed body or stale version is refused")]
    public async Task IT_PLATFORM_001_ReplyReplayIsIdempotent()
    {
        var now = DateTimeOffset.UtcNow;
        var actor = Guid.NewGuid();
        var request = SupportRequestRules.CreateForCompany(Guid.NewGuid(), actor, "Support", "Details", now);
        await using (var db = fixture.Open())
        {
            db.Add(request);
            await db.SaveChangesAsync();
        }

        var input = new SupportReplyInput(Guid.NewGuid(), 0, "Please investigate");
        async Task Apply(SupportReplyInput value)
        {
            await using var db = fixture.Open();
            await ApplyAsync(db, request.SupportRequestId, actor, "BUSINESS", "REPLY", value, now);
        }

        await Apply(input);
        await Apply(input); // Fresh connection, persisted replay rather than in-memory deduplication.
        await Assert.ThrowsAsync<ConflictException>(() => Apply(input with { Body = "Different content" }));
        await Assert.ThrowsAsync<ConflictException>(() => Apply(input with { ClientRequestId = Guid.NewGuid() }));
        await using var read = fixture.Open();
        Assert.Equal(1, await read.SupportMessages.CountAsync(x => x.SupportRequestId == request.SupportRequestId));
        Assert.Equal(1, await read.OutboxMessages.CountAsync(x => x.AggregateId == request.SupportRequestId));
        Assert.Equal(1, (await read.SupportRequests.SingleAsync(x => x.SupportRequestId == request.SupportRequestId)).Version);
    }

    [Fact(DisplayName = "IT-PLATFORM-002: A resolved request refuses further replies; messages and events stay consistent")]
    public async Task IT_PLATFORM_002_ResolvedRequestIsClosed()
    {
        var now = DateTimeOffset.UtcNow;
        var actor = Guid.NewGuid();
        var request = SupportRequestRules.CreateForCompany(Guid.NewGuid(), actor, "Support", "Details", now);
        await using (var db = fixture.Open())
        {
            db.Add(request);
            await db.SaveChangesAsync();
        }

        async Task Apply(string action, string role, long version)
        {
            await using var db = fixture.Open();
            await ApplyAsync(db, request.SupportRequestId, role == "BUSINESS" ? actor : request.SupportRequestId, role, action, new(Guid.NewGuid(), version, "Support update"), now);
        }

        await Apply("REPLY", "SA", 0);
        await Apply("RESOLVE", "SA", 1);
        await Assert.ThrowsAsync<ConflictException>(() => Apply("REPLY", "BUSINESS", 2));
        await using var read = fixture.Open();
        var current = await read.SupportRequests.SingleAsync(x => x.SupportRequestId == request.SupportRequestId);
        Assert.Equal(SupportRequestStatus.RESOLVED, current.Status);
        Assert.Equal(2, current.Version);
        Assert.Equal(2, await read.SupportMessages.CountAsync(x => x.SupportRequestId == request.SupportRequestId));
        Assert.Equal(2, await read.OutboxMessages.CountAsync(x => x.AggregateId == request.SupportRequestId));
    }

    private static BillingInvoiceEnvelope Envelope(Guid account, Guid tenant, string action = "SUBMITTED", string last4 = "6789") => new(
        Guid.NewGuid(), BillingInvoiceEnvelope.PayoutType, 1, DateTimeOffset.UtcNow.AddSeconds(-1), "billing-payment-service", "PayoutAccount", account,
        JsonSerializer.SerializeToElement(new { payoutAccountId = account, tenantId = tenant, action, bankName = "Vietcombank", accountLast4 = last4, occurredAt = DateTimeOffset.UtcNow }));

    private async Task ProcessAsync(BillingInvoiceEnvelope envelope)
    {
        await using var db = fixture.Open();
        await new BillingInvoiceEvents(db, null!, null!, TimeProvider.System).ProcessAsync(envelope, default);
    }

    [Fact(DisplayName = "IT-PLATFORM-003: A receiving-account review event from billing queues one notice; replay and bad payloads add nothing")]
    public async Task IT_PLATFORM_003_PayoutReviewNoticeQueuedOnce()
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
