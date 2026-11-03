using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Infrastructure.Persistence;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

public sealed class Report5PersistenceTests(Report5Fixture fixture) : IClassFixture<Report5Fixture>
{
    [Fact(DisplayName = "IT-B2B-001: Concurrent invitations for the same company pair commit exactly one connection")]
    public async Task Pair_unique_under_two_writers()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid();
        async Task<bool> Attempt(Guid from, Guid to)
        {
            await using var db = fixture.Open(); db.Connections.Add(ConnectionRules.Request(from, to, DateTimeOffset.UtcNow));
            try { await db.SaveChangesAsync(); return true; } catch (DbUpdateException error) when (error.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }) { return false; }
        }
        var results = await Task.WhenAll(Attempt(a, b), Attempt(b, a)); Assert.Single(results, x => x);
        await using var read = fixture.Open(); var pair = CompanyPairRules.Create(a, b); Assert.Equal(1, await read.Connections.CountAsync(x => x.CompanyAId == pair.CompanyAId && x.CompanyBId == pair.CompanyBId));
    }
    [Fact(DisplayName = "IT-B2B-002: Clearing A history preserves B history and later messages remain visible to both")]
    public async Task Personal_clear_preserves_other_participant()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var accountA = Guid.NewGuid(); var accountB = Guid.NewGuid();
        await using var db = fixture.Open(); var now = new DateTimeOffset(2026, 10, 29, 0, 0, 0, TimeSpan.Zero);
        var connection = ConnectionRules.Request(a, b, now); connection.Transition(b, "CONNECTED", 0, now); var conversation = ConversationRules.Open(connection, a, now);
        db.AddRange(connection, conversation); var old = MessageRules.Send(conversation.ConversationId, accountB, b, "TEXT", "Tin cũ", 0, 4000, now); db.Add(old); await db.SaveChangesAsync();
        db.ConversationHistoryClears.Add(new() { RequestId = Guid.NewGuid(), ConversationId = conversation.ConversationId, AccountId = accountA, ThroughSequence = old.Sequence, ClearedAt = now.AddSeconds(1) }); await db.SaveChangesAsync();
        var repository = new MessagingStore(db);
        Assert.Empty((await repository.ListAsync(conversation.ConversationId, accountA, 1, 20, default)).Items);
        Assert.Single((await repository.ListAsync(conversation.ConversationId, accountB, 1, 20, default)).Items);
        var next = MessageRules.Send(conversation.ConversationId, accountB, b, "TEXT", "Tin mới", 0, 4000, now.AddSeconds(2)); db.Add(next); await db.SaveChangesAsync();
        Assert.Single((await repository.ListAsync(conversation.ConversationId, accountA, 1, 20, default)).Items);
        Assert.Equal(2, (await repository.ListAsync(conversation.ConversationId, accountB, 1, 20, default)).Items.Count);
        Assert.Null(await repository.GetConversationAsync(Guid.NewGuid(), conversation.ConversationId, default));
    }
    [Fact(DisplayName = "IT-B2B-003: Reply receipts are unique per message and reader in PostgreSQL")]
    public async Task Receipt_cannot_be_duplicated()
    {
        var a = Guid.NewGuid(); var b = Guid.NewGuid(); var now = DateTimeOffset.UtcNow; await using var db = fixture.Open();
        var connection = ConnectionRules.Request(a, b, now); connection.Transition(b, "CONNECTED", 0, now); var conversation = ConversationRules.Open(connection, a, now);
        var message = MessageRules.Send(conversation.ConversationId, Guid.NewGuid(), a, "TEXT", "Tin kiểm thử", 0, 4000, now); var account = Guid.NewGuid();
        db.AddRange(connection, conversation, message, MessageReceiptRules.Create(message.MessageId, account)); await db.SaveChangesAsync();
        await using var duplicate = fixture.Open(); duplicate.Add(MessageReceiptRules.Create(message.MessageId, account)); await Report5Fixture.Reject(() => duplicate.SaveChangesAsync(), PostgresErrorCodes.UniqueViolation);
    }
    [Fact(DisplayName = "IT-B2B-004: Anonymous clients cannot read personal cards or admin measurement units")]
    public async Task Api_protects_private_networking()
    { await using var api = fixture.Api(); await api.AssertAnonymousDenied($"/api/companies/{Guid.NewGuid()}/b2b/business-cards/personal", "/api/admin/measurement-units"); }
}
