using BizConnect.B2BNetworking.Domain.Rules;
using BizConnect.B2BNetworking.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.B2BNetworking.IntegrationTests;

// Feature 11 "B2B networking and measurement units" of the Test Report.
public sealed partial class NetworkingTests(B2BDatabase fixture, Xunit.Abstractions.ITestOutputHelper output) : IClassFixture<B2BDatabase>
{
    [Fact(DisplayName = "IT-B2B-001: Two companies inviting each other at the same time end up with exactly one connection")]
    public async Task IT_B2B_001_OneConnectionPerCompanyPair()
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

    [Fact(DisplayName = "IT-B2B-002: Clearing chat history hides old messages for that person only; later messages reach both")]
    public async Task IT_B2B_002_ClearHistoryAffectsOneSide()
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

    [Fact(DisplayName = "IT-B2B-003: The service seed installs the standard measurement units once, with one-level conversions")]
    public async Task IT_B2B_003_StandardUnitsAreSeeded()
    {
        Assert.Equal(1000m, await fixture.Scalar("""SELECT u."FactorToBase" FROM "MeasurementUnit" u JOIN "MeasurementUnit" b ON b."MeasurementUnitId" = u."BaseUnitId" WHERE u."Code" = 'DVT-STD-TAN' AND b."Code" = 'DVT-STD-KG'"""));
        Assert.Equal(2m, await fixture.Scalar("""SELECT "FactorToBase" FROM "MeasurementUnit" WHERE "Code" = 'DVT-STD-C40'"""));
        Assert.Equal(0L, await fixture.Scalar("""SELECT count(*) FROM (SELECT lower("Name") FROM "MeasurementUnit" GROUP BY 1 HAVING count(*) > 1) d"""));
        Assert.Equal(0L, await fixture.Scalar("""SELECT count(*) FROM "MeasurementUnit" u JOIN "MeasurementUnit" b ON b."MeasurementUnitId" = u."BaseUnitId" WHERE b."BaseUnitId" IS NOT NULL"""));
        Assert.Equal(0L, await fixture.Scalar("""SELECT count(*) FROM "MeasurementUnit" WHERE lower("Name") IN ('chục', 'sào', 'lạng') AND "Code" LIKE 'DVT-STD-%'"""));
    }
}
