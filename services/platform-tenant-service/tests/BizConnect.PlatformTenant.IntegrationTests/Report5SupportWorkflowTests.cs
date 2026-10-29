using BizConnect.PlatformTenant.Application.Support;
using BizConnect.PlatformTenant.Domain.Entities;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Application.Common;
using BizConnect.PlatformTenant.Infrastructure.Persistence.Repositories;
using BizConnect.Storage;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

public sealed class Report5SupportWorkflowTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    // These operations must never touch file storage. Unexpected access fails the test.
    private sealed class UnusedStorage : IPrivateFileStorage
    {
        public Task<StoredPrivateFile> PutAsync(string kind, Guid owner, Guid file, byte[] bytes, CancellationToken ct) => throw new InvalidOperationException("Unexpected file write");
        public Task<byte[]> ReadAsync(string kind, Guid owner, string key, string checksum, int size, CancellationToken ct) => throw new InvalidOperationException("Unexpected file read");
        public Task DeleteAsync(string kind, Guid owner, string key, CancellationToken ct) => throw new InvalidOperationException("Unexpected file delete");
    }

    [Fact(DisplayName = "IT-PLATFORM-004: Reply replay is durable; changed payload and stale version create no extra message or event")]
    public async Task Reply_replay_and_conflicts_use_one_transaction()
    {
        var now = DateTimeOffset.UtcNow;
        var actor = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), actor, "Support", "Details", now);
        await using (var db = fixture.Open()) { db.Add(request); await db.SaveChangesAsync(); }
        var input = new SupportReplyInput(Guid.NewGuid(), 0, "Please investigate");
        async Task Apply(SupportReplyInput value)
        {
            await using var db = fixture.Open();
            await new SupportConversationRepository(db, new UnusedStorage()).ApplyAsync(null, request.SupportRequestId, actor, "BUSINESS", "REPLY", value, now, default);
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

    [Fact(DisplayName = "IT-PLATFORM-005: Outbox insert failure rolls back support state, version and message together")]
    public async Task Outbox_failure_rolls_back_reply()
    {
        var now = DateTimeOffset.UtcNow;
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), Guid.NewGuid(), "Support", "Details", now);
        await using (var db = fixture.Open()) { db.Add(request); await db.SaveChangesAsync(); }
        // Fault exists only in this fixture's generated database and only for this request.
        var suffix = Guid.NewGuid().ToString("N");
        var function = "r5_fail_" + suffix;
        await fixture.Execute($"CREATE FUNCTION {function}() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.aggregate_id = '{request.SupportRequestId}'::uuid THEN RAISE EXCEPTION 'report5 injected outbox failure' USING ERRCODE = '23514'; END IF; RETURN NEW; END $$; CREATE TRIGGER {function} BEFORE INSERT ON outbox_messages FOR EACH ROW EXECUTE FUNCTION {function}();");
        try
        {
            await using var db = fixture.Open();
            await Assert.ThrowsAsync<DbUpdateException>(() => new SupportConversationRepository(db, new UnusedStorage()).ApplyAsync(null, request.SupportRequestId, Guid.NewGuid(), "SA", "REPLY", new(Guid.NewGuid(), 0, "Investigating"), now, default));
            await using var read = fixture.Open();
            var unchanged = await read.SupportRequests.SingleAsync(x => x.SupportRequestId == request.SupportRequestId);
            Assert.Equal(0, unchanged.Version);
            Assert.Equal(SupportRequestStatus.OPEN, unchanged.Status);
            Assert.False(await read.SupportMessages.AnyAsync(x => x.SupportRequestId == request.SupportRequestId));
            Assert.False(await read.OutboxMessages.AnyAsync(x => x.AggregateId == request.SupportRequestId));
        }
        finally { await fixture.Execute($"DROP TRIGGER {function} ON outbox_messages; DROP FUNCTION {function}();"); }
    }

    [Fact(DisplayName = "IT-PLATFORM-006: Resolved support rejects replies until requester reopens; history and events remain consistent")]
    public async Task Closed_request_requires_explicit_reopen()
    {
        var now = DateTimeOffset.UtcNow;
        var actor = Guid.NewGuid();
        var request = SupportRequest.CreateForCompany(Guid.NewGuid(), actor, "Support", "Details", now);
        await using (var db = fixture.Open()) { db.Add(request); await db.SaveChangesAsync(); }
        async Task Apply(string action, string role, long version)
        {
            await using var db = fixture.Open();
            await new SupportConversationRepository(db, new UnusedStorage()).ApplyAsync(null, request.SupportRequestId, role == "BUSINESS" ? actor : request.SupportRequestId, role, action, new(Guid.NewGuid(), version, "Support update"), now, default);
        }
        await Apply("REPLY", "SA", 0);
        await Apply("RESOLVE", "SA", 1);
        await Assert.ThrowsAsync<ConflictException>(() => Apply("REPLY", "BUSINESS", 2));
        await Apply("REOPEN", "BUSINESS", 2);
        await using var read = fixture.Open();
        var current = await read.SupportRequests.SingleAsync(x => x.SupportRequestId == request.SupportRequestId);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS, current.Status);
        Assert.Equal(3, current.Version);
        Assert.Equal(3, await read.SupportMessages.CountAsync(x => x.SupportRequestId == request.SupportRequestId));
        Assert.Equal(3, await read.OutboxMessages.CountAsync(x => x.AggregateId == request.SupportRequestId));
    }
}
