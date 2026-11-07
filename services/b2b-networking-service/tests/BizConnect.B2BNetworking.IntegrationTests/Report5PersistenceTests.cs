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

    [Fact(DisplayName = "IT-B2B-005: Migration seeds the standard unit catalog once, with one-level conversions")]
    public async Task Standard_units_are_seeded()
    {
        Assert.Equal(1000m, await fixture.Scalar("""SELECT u."FactorToBase" FROM "MeasurementUnit" u JOIN "MeasurementUnit" b ON b."MeasurementUnitId" = u."BaseUnitId" WHERE u."Code" = 'DVT-STD-TAN' AND b."Code" = 'DVT-STD-KG'"""));
        Assert.Equal(2m, await fixture.Scalar("""SELECT "FactorToBase" FROM "MeasurementUnit" WHERE "Code" = 'DVT-STD-C40'"""));
        Assert.Equal(0L, await fixture.Scalar("""SELECT count(*) FROM (SELECT lower("Name") FROM "MeasurementUnit" GROUP BY 1 HAVING count(*) > 1) d"""));
        Assert.Equal(0L, await fixture.Scalar("""SELECT count(*) FROM "MeasurementUnit" u JOIN "MeasurementUnit" b ON b."MeasurementUnitId" = u."BaseUnitId" WHERE b."BaseUnitId" IS NOT NULL"""));
        Assert.Equal(0L, await fixture.Scalar("""SELECT count(*) FROM "MeasurementUnit" WHERE lower("Name") IN ('chục', 'sào', 'lạng') AND "Code" LIKE 'DVT-STD-%'"""));
    }

    [Fact(DisplayName = "IT-B2B-006: PostgreSQL rejects half conversions and removing a base unit")]
    public async Task Conversion_constraints_hold()
    {
        await using var db = fixture.Open();
        var tan = await db.MeasurementUnits.SingleAsync(x => x.Code == "DVT-STD-TAN");
        tan.FactorToBase = null;
        await Report5Fixture.Reject(() => db.SaveChangesAsync(), PostgresErrorCodes.CheckViolation);
        await using var other = fixture.Open();
        other.MeasurementUnits.Remove(await other.MeasurementUnits.SingleAsync(x => x.Code == "DVT-STD-KG"));
        await Report5Fixture.Reject(() => other.SaveChangesAsync(), PostgresErrorCodes.RestrictViolation);
    }

    [Fact(DisplayName = "IT-B2B-007: Stores refuse two-level conversions, deleting a base and packaging on a standard unit")]
    public async Task Stores_guard_unit_conversions()
    {
        await using var db = fixture.Open();
        var units = new MeasurementUnitStore(db);
        var tan = await db.MeasurementUnits.AsNoTracking().SingleAsync(x => x.Code == "DVT-STD-TAN");
        var kg = await db.MeasurementUnits.AsNoTracking().SingleAsync(x => x.Code == "DVT-STD-KG");
        var twoLevels = await Assert.ThrowsAsync<BizConnect.B2BNetworking.Application.Common.RequestFailure>(() =>
            units.SaveAsync(null, new("kiloton", true, null, tan.MeasurementUnitId, 1000), DateTimeOffset.UtcNow, default));
        Assert.Equal("INVALID_MEASUREMENT_UNIT_CONVERSION", twoLevels.Code);
        await using var deleting = fixture.Open();
        var inUse = await Assert.ThrowsAsync<BizConnect.B2BNetworking.Application.Common.RequestFailure>(() =>
            new MeasurementUnitStore(deleting).DeleteAsync(kg.MeasurementUnitId, kg.Version, default));
        Assert.Equal("MEASUREMENT_UNIT_IN_USE", inUse.Code);
        var carton = await db.MeasurementUnits.AsNoTracking().SingleAsync(x => x.Code == "DVT-STD-CARTON");
        var piece = await db.MeasurementUnits.AsNoTracking().SingleAsync(x => x.Code == "DVT-STD-CAI");
        await new BusinessNeedStore(db, null!).ValidateTradeReferencesAsync(new(Quantity: 10, UnitId: carton.MeasurementUnitId, PackContentQuantity: 50, PackContentUnitId: piece.MeasurementUnitId), null, default);
        var standard = await Assert.ThrowsAsync<BizConnect.B2BNetworking.Application.Common.RequestFailure>(() => new BusinessNeedStore(db, null!)
            .ValidateTradeReferencesAsync(new(Quantity: 10, UnitId: tan.MeasurementUnitId, PackContentQuantity: 1000, PackContentUnitId: piece.MeasurementUnitId), null, default));
        Assert.Equal("NEED_PACKAGING_NOT_ALLOWED_FOR_STANDARD_UNIT", standard.Code);
    }
}
