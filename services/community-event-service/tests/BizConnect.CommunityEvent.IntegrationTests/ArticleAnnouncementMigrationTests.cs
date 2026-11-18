using System.Text.Json;
using BizConnect.CommunityEvent.Domain.Enums;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Domain.Rules;
using BizConnect.CommunityEvent.Domain.ValueObjects;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Migrations;
using BizConnect.CommunityEvent.Infrastructure.Persistence.Stores;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

public sealed class ArticleAnnouncementMigrationTests(CommunityDatabase fixture) : IClassFixture<CommunityDatabase>
{
    private const string Previous = "20261114120246_AddAdminActivity";
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    private CommunityEventDbContext Open(string schema)
    {
        var connection = new NpgsqlConnectionStringBuilder(fixture.ConnectionString) { SearchPath = $"{schema},public" };
        return new(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql(connection.ConnectionString,
            options => options.MigrationsHistoryTable("__EFMigrationsHistory", schema)).Options);
    }

    private static OutboxMessage Message(object payload, int version = 1, string type = "CommunityArticlePublished", OutboxStatus status = OutboxStatus.PENDING)
    {
        var message = OutboxMessageRules.CreatePending(new(Guid.NewGuid(), type, version, JsonSerializer.Serialize(payload), Now.AddHours(-1), "Article", Guid.NewGuid()));
        message.Status = status;
        message.LastError = "KEEP";
        message.NextAttemptAt = Now.AddMinutes(-1);
        if (status == OutboxStatus.PUBLISHED) message.PublishedAt = Now;
        return message;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetiresOnlyLegacyOptOutJobsAndPreservesDeliveryAndRollback(bool isolated)
    {
        var schema = isolated ? "t_" + Guid.NewGuid().ToString("N") : "public";
        if (isolated) await fixture.Execute($"CREATE SCHEMA \"{schema}\"");
        await using var db = Open(schema);
        await db.GetService<IMigrator>().MigrateAsync(Previous);
        var quiet = Message(new { notifyReaders = false });
        var missing = Message(new { articleId = Guid.NewGuid() });
        var failedQuiet = Message(new { notifyReaders = false }, status: OutboxStatus.FAILED);
        var pending = Message(new { notifyReaders = true });
        var failed = Message(new { notifyReaders = true }, status: OutboxStatus.FAILED);
        var current = Message(new { articleId = Guid.NewGuid() }, version: 2);
        var terminal = Message(new { notifyReaders = false }, status: OutboxStatus.PUBLISHED);
        var unrelated = Message(new { notifyReaders = false }, type: "CommunityNoticeSent");
        db.OutboxMessages.AddRange(quiet, missing, failedQuiet, pending, failed, current, terminal, unrelated);
        await db.SaveChangesAsync();
        var before = await db.OutboxMessages.AsNoTracking().ToDictionaryAsync(x => x.EventId);

        await db.Database.MigrateAsync();
        db.ChangeTracker.Clear();
        var rows = await db.OutboxMessages.AsNoTracking().ToDictionaryAsync(x => x.EventId);
        foreach (var old in new[] { quiet, missing, failedQuiet })
        {
            var row = rows[old.EventId];
            Assert.Equal(OutboxStatus.PUBLISHED, row.Status);
            Assert.Equal("LEGACY_ARTICLE_ANNOUNCEMENT_SKIPPED", row.LastError);
            Assert.Null(row.NextAttemptAt);
            Assert.True(row.PublishedAt >= row.OccurredAt);
            Assert.Equal(before[old.EventId].Payload, row.Payload);
            Assert.Equal(old.RetryCount, row.RetryCount);
        }
        Assert.Equal(OutboxStatus.PENDING, rows[pending.EventId].Status);
        Assert.Equal(OutboxStatus.FAILED, rows[failed.EventId].Status);
        Assert.Equal(OutboxStatus.PENDING, rows[current.EventId].Status);
        Assert.Equal("KEEP", rows[terminal.EventId].LastError);
        Assert.Equal(before[terminal.EventId].PublishedAt, rows[terminal.EventId].PublishedAt);
        Assert.Equal(OutboxStatus.PENDING, rows[unrelated.EventId].Status);

        // Reapplying the data operation cannot reopen jobs or touch the unrelated notice.
        foreach (var operation in new RetireLegacyQuietArticleAnnouncements().UpOperations.OfType<SqlOperation>())
            await db.Database.ExecuteSqlRawAsync(operation.Sql);
        Assert.Equal(3, await db.OutboxMessages.CountAsync(x => x.LastError == "LEGACY_ARTICLE_ANNOUNCEMENT_SKIPPED"));

        var claimed = new List<Guid>();
        var queue = new AnnouncementDeliveryStore(db);
        while (await queue.WithArticleAnnouncementAsync(Now, message =>
        {
            if (message is null) return Task.FromResult(false);
            claimed.Add(message.EventId);
            OutboxMessageRules.MarkPublished(message, Now);
            return Task.FromResult(true);
        }, default)) { }
        Assert.Equal(new[] { pending.EventId, failed.EventId, current.EventId }.Order(), claimed.Order());

        var rollback = Message(new { articleId = Guid.NewGuid() }, version: 2);
        db.OutboxMessages.Add(rollback);
        await db.SaveChangesAsync();
        await db.GetService<IMigrator>().MigrateAsync(Previous);
        db.ChangeTracker.Clear();
        var compatible = await db.OutboxMessages.AsNoTracking().SingleAsync(x => x.EventId == rollback.EventId);
        Assert.Equal(OutboxStatus.PENDING, compatible.Status);
        Assert.True(JsonDocument.Parse(compatible.Payload).RootElement.GetProperty("notifyReaders").GetBoolean());
        Assert.Equal(3, await db.OutboxMessages.CountAsync(x => x.LastError == "LEGACY_ARTICLE_ANNOUNCEMENT_SKIPPED"));
        await db.Database.MigrateAsync();
    }

    [Fact]
    public async Task UnexpectedLegacyMarkerPreventsUnsafeMigration()
    {
        var schema = "t_" + Guid.NewGuid().ToString("N");
        await fixture.Execute($"CREATE SCHEMA \"{schema}\"");
        await using var db = Open(schema);
        await db.GetService<IMigrator>().MigrateAsync(Previous);
        var message = Message(new { notifyReaders = "unknown" });
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();
        var error = await Assert.ThrowsAsync<PostgresException>(() => db.Database.MigrateAsync());
        Assert.Equal("P0001", error.SqlState);
        db.ChangeTracker.Clear();
        Assert.Equal(OutboxStatus.PENDING, (await db.OutboxMessages.SingleAsync()).Status);
    }
}
