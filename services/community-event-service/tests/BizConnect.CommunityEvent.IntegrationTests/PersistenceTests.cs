using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class PersistenceTests
{
    private static MessageData Data() => new(Guid.NewGuid(), "example.changed.v1", 1,
        """{"name":"example","nested":{"enabled":true}}""", DateTimeOffset.UtcNow);

    [Fact]
    public async Task InboxDuplicateHasOneRowAndOneSideEffect()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<CommunityEventDbContext>().UseSqlite(connection).Options;
        await using var db = new CommunityEventDbContext(options);
        await db.Database.EnsureCreatedAsync();
        var data = Data();
        var repository = new IntegrationRepository(db);
        var effects = 0;
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            if (await repository.ReceiveAsync(InboxMessage.Receive(data, "producer", data.OccurredAt))) effects++;
            if (await repository.ReceiveAsync(InboxMessage.Receive(data, "producer", data.OccurredAt))) effects++;
            await transaction.CommitAsync();
        }
        Assert.Equal(1, effects);
        var stored = Assert.Single(await db.InboxMessages.ToListAsync());
        Assert.Equal(data.Payload, stored.Payload);
        Assert.Equal("PENDING", stored.Status);
        stored.MarkProcessed(DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        Assert.Equal("PROCESSED", (await db.InboxMessages.SingleAsync()).Status);
        await using var other = new CommunityEventDbContext(options);
        Assert.False(await new IntegrationRepository(other).ReceiveAsync(InboxMessage.Receive(data, "producer", data.OccurredAt)));
    }

    [Fact]
    public async Task InboxAndOutboxParticipateInCallerTransaction()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var repository = new IntegrationRepository(db);
        var data = Data();
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            Assert.True(await repository.ReceiveAsync(InboxMessage.Receive(data, "producer", data.OccurredAt)));
            repository.Append(OutboxMessage.CreatePending(Data()));
            await db.SaveChangesAsync();
            await transaction.RollbackAsync();
        }
        db.ChangeTracker.Clear();
        Assert.Empty(await db.InboxMessages.ToListAsync());
        Assert.Empty(await db.OutboxMessages.ToListAsync());
        Assert.True(await repository.ReceiveAsync(InboxMessage.Receive(data, "producer", data.OccurredAt)));
    }

    [Fact]
    public async Task OutboxRoundTripsFailedAndPublishedState()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var data = Data();
        var message = OutboxMessage.CreatePending(data);
        new IntegrationRepository(db).Append(message);
        Assert.Equal(0, await db.OutboxMessages.CountAsync()); // Append never commits independently.
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        message = await db.OutboxMessages.SingleAsync();
        Assert.Equal(data.Payload, message.Payload);
        Assert.Equal("PENDING", message.Status);
        message.MarkFailed("TRANSPORT_FAILURE");
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        message = await db.OutboxMessages.SingleAsync();
        Assert.Equal(1, message.RetryCount);
        Assert.Equal("FAILED", message.Status);
        var at = DateTimeOffset.UtcNow;
        message.MarkPublished(at);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        message = await db.OutboxMessages.SingleAsync();
        Assert.Equal(at, message.PublishedAt);
        Assert.Equal("PUBLISHED", message.Status);
        Assert.Empty(await db.OutboxMessages.Where(x => x.Status == "PENDING" || x.Status == "FAILED").ToListAsync());
    }

    [Fact]
    public void PhaseOneIntegrationModelAndHistoricalMigrationRemainUnchanged()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var entities = db.Model.GetEntityTypes().Where(x => x.ClrType == typeof(InboxMessage) || x.ClrType == typeof(OutboxMessage)).ToArray();
        Assert.Equal(2, entities.Length);
        Assert.All(entities, entity =>
        {
            Assert.Empty(entity.GetForeignKeys());
            Assert.Equal("jsonb", entity.FindProperty("Payload")!.GetColumnType());
            Assert.Equal("EventId", Assert.Single(entity.FindPrimaryKey()!.Properties).Name);
            Assert.Null(entity.FindProperty("Version"));
            foreach (var name in new[] { "NextAttemptAt", "ClaimToken", "LeaseUntil", "ClaimedBy", "ProcessingToken" })
                Assert.Null(entity.FindProperty(name));
        });
        Assert.NotNull(db.Model.FindEntityType(typeof(OutboxMessage))!.FindProperty("PublishedAt"));
        var assembly = db.GetService<IMigrationsAssembly>();
        var migration = assembly.CreateMigration(assembly.Migrations.Single(x => x.Key.EndsWith("_AddCommunityEventIntegrationCore")).Value, db.Database.ProviderName!);
        var tables = migration.UpOperations.OfType<CreateTableOperation>().ToArray();
        Assert.Equal(new[] { "inbox_messages", "outbox_messages" }, tables.Select(t => t.Name).Order().ToArray());
        Assert.All(tables, table => Assert.Empty(table.ForeignKeys));
        Assert.Equal(2, migration.UpOperations.OfType<CreateIndexOperation>().Count());
        var script = db.GetService<IMigrator>().GenerateScript();
        Assert.Contains("jsonb", script);
        Assert.Contains("published_at", script);
        Assert.False(db.Database.HasPendingModelChanges());
    }

    [Fact]
    public void PendingQueryIsBoundedAndExcludesPublishedInPostgreSqlSql()
    {
        using var db = new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql().Options);
        var sql = db.OutboxMessages.Where(x => x.Status == "PENDING" || x.Status == "FAILED")
            .OrderBy(x => x.OccurredAt).Take(10).ToQueryString();
        Assert.Contains("LIMIT", sql);
        Assert.DoesNotContain("'PUBLISHED'", sql);
    }
}
