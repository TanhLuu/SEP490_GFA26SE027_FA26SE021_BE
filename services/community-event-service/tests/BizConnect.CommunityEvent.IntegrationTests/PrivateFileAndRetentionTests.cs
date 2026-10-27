using BizConnect.CommunityEvent.Domain;
using BizConnect.CommunityEvent.Domain.Integration;
using BizConnect.CommunityEvent.Infrastructure.Persistence;
using BizConnect.Persistence;
using BizConnect.Storage;
using BizConnect.Testing;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace BizConnect.CommunityEvent.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PrivateFileAndRetentionTests(PostgresFixture fixture)
{
    private sealed class Clock(DateTimeOffset now) : TimeProvider { public override DateTimeOffset GetUtcNow()=>now; }

    [Theory]
    [InlineData("article")]
    [InlineData("support")]
    [InlineData("tenant-change")]
    public async Task PrivateFilesRoundTripAndRejectOtherOwnersOverwritesAndTampering(string kind)
    {
        using var files=new TemporaryPrivateFiles();var owner=Guid.NewGuid();var id=Guid.NewGuid();byte[] bytes=[1,2,3,4,5,6,7,8,9,10,11,12];
        var stored=await files.Storage.PutAsync(kind,owner,id,bytes,default);
        Assert.Equal(bytes,await files.Storage.ReadAsync(kind,owner,stored.ObjectKey,stored.ChecksumSha256,stored.Size,default));
        var denied=await Assert.ThrowsAsync<PrivateFileException>(()=>files.Storage.ReadAsync(kind,Guid.NewGuid(),stored.ObjectKey,stored.ChecksumSha256,stored.Size,default));
        Assert.Equal("PRIVATE_FILE_KEY_INVALID",denied.Code);
        await Assert.ThrowsAnyAsync<IOException>(()=>files.Storage.PutAsync(kind,owner,id,[9,9,9,9],default));
        Assert.Equal(bytes,await files.Storage.ReadAsync(kind,owner,stored.ObjectKey,stored.ChecksumSha256,stored.Size,default));
        await File.WriteAllBytesAsync(Path.Combine(files.Root,stored.ObjectKey),new byte[bytes.Length]);
        var corrupt=await Assert.ThrowsAsync<PrivateFileException>(()=>files.Storage.ReadAsync(kind,owner,stored.ObjectKey,stored.ChecksumSha256,stored.Size,default));
        Assert.Equal("PRIVATE_FILE_CHECKSUM_MISMATCH",corrupt.Code);
    }

    [PostgresFact]
    public async Task FileMigrationStopsBeforeDroppingUnconvertedBytesAndCutoverIsResumable()
    {
        var schema="t_"+Guid.NewGuid().ToString("N");await fixture.Query($"CREATE SCHEMA \"{schema}\"");
        try
        {
            var connection=new NpgsqlConnectionStringBuilder(fixture.Connection){SearchPath=schema}.ConnectionString;
            await using var db=new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql(connection,o=>o.MigrationsHistoryTable("__EFMigrationsHistory",schema)).Options);
            var migrator=Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Migrations.IMigrator>(db);
            var previous=db.Database.GetMigrations().TakeWhile(m=>!m.EndsWith("_StoreArticleFilesOutsideDatabase")).Last();
            await migrator.MigrateAsync(previous);
            var tenant=Guid.NewGuid();var file=Guid.NewGuid();byte[] bytes=[1,2,3,4];
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO article_files(file_id,tenant_id,uploaded_by_account_id,file_name,content_type,content,created_at,retained) VALUES({file},{tenant},{Guid.NewGuid()},'old.bin','application/octet-stream',{bytes},{DateTimeOffset.UtcNow},true)");
            var blocked=await Assert.ThrowsAsync<PostgresException>(()=>db.Database.MigrateAsync());
            Assert.Contains("cutover incomplete",blocked.MessageText);
            using var files=new TemporaryPrivateFiles();var table=new PrivateFileTable("article_files","file_id","tenant_id","article");
            Assert.Equal(1,await files.CopyLegacyAsync(db,table));
            var cutover=new PrivateFileCutover<CommunityEventDbContext>(db,files.Storage,new[]{table});
            Assert.Equal(0,await cutover.CopyAsync(default));Assert.Equal(1,await cutover.VerifyAsync(default));
            await db.Database.MigrateAsync();
            Assert.Equal(bytes,(await new ArticleWorkspaceStore(db,files.Storage).FileAsync(tenant,file,default))!.Content);
            Assert.Equal(0,await cutover.CopyAsync(default));
        }
        finally{await fixture.Query($"DROP SCHEMA \"{schema}\" CASCADE");}
    }

    [PostgresFact]
    public async Task RetentionIsBoundedAndPreservesPendingFailedRecentAndUntimestampedMessages()
    {
        var schema="t_"+Guid.NewGuid().ToString("N");await fixture.Query($"CREATE SCHEMA \"{schema}\"");
        try
        {
            var connection=new NpgsqlConnectionStringBuilder(fixture.Connection){SearchPath=schema}.ConnectionString;
            await using var db=new CommunityEventDbContext(new DbContextOptionsBuilder<CommunityEventDbContext>().UseNpgsql(connection,o=>o.MigrationsHistoryTable("__EFMigrationsHistory",schema)).Options);
            await db.Database.MigrateAsync();var now=new DateTimeOffset(2030,1,1,0,0,0,TimeSpan.Zero);
            OutboxMessage Outbox(OutboxStatus status,DateTimeOffset? completed){var row=OutboxMessage.CreatePending(new(Guid.NewGuid(),"Test",1,"{}",now.AddDays(-90)));db.Add(row);db.Entry(row).Property(x=>x.Status).CurrentValue=status;db.Entry(row).Property(x=>x.PublishedAt).CurrentValue=completed;return row;}
            InboxMessage Inbox(InboxStatus status,DateTimeOffset? completed){var row=InboxMessage.Receive(new(Guid.NewGuid(),"Test",1,"{}",now.AddDays(-90)),"test",now.AddDays(-89));db.Add(row);db.Entry(row).Property(x=>x.Status).CurrentValue=status;db.Entry(row).Property(x=>x.ProcessedAt).CurrentValue=completed;return row;}
            var expired=Enumerable.Range(0,5).Select(_=>Outbox(OutboxStatus.PUBLISHED,now.AddDays(-8))).ToArray();
            var expiredInbox=Enumerable.Range(0,5).Select(_=>Inbox(InboxStatus.PROCESSED,now.AddDays(-31))).ToArray();
            Outbox(OutboxStatus.PENDING,now.AddDays(-60));Outbox(OutboxStatus.FAILED,now.AddDays(-60));Outbox(OutboxStatus.PUBLISHED,null);
            Outbox(OutboxStatus.PUBLISHED,now.AddDays(-7));Outbox(OutboxStatus.PUBLISHED,now.AddDays(-1));
            Inbox(InboxStatus.PENDING,now.AddDays(-60));Inbox(InboxStatus.FAILED,now.AddDays(-60));Inbox(InboxStatus.PROCESSED,null);Inbox(InboxStatus.PROCESSED,now.AddDays(-30));
            await db.SaveChangesAsync();db.ChangeTracker.Clear();
            var options=new IntegrationRetentionOptions(false,BatchSize:1,MaxBatchesPerRun:2);
            var service=new IntegrationRetentionService<CommunityEventDbContext>(db,options,new(),new Clock(now));
            Assert.Equal(new IntegrationRetentionResult(2,2),await service.PurgeAsync(default));
            Assert.Equal(3,await db.OutboxMessages.CountAsync(x=>expired.Select(e=>e.EventId).Contains(x.EventId)));
            Assert.Equal(3,await db.InboxMessages.CountAsync(x=>expiredInbox.Select(e=>e.EventId).Contains(x.EventId)));
            var protectedInbox=new IntegrationRetentionService<CommunityEventDbContext>(db,options,new(KeepInbox:true),new Clock(now));
            Assert.Equal(new IntegrationRetentionResult(2,0),await protectedInbox.PurgeAsync(default));
            Assert.Equal(new IntegrationRetentionResult(1,2),await service.PurgeAsync(default));
            Assert.Equal(new IntegrationRetentionResult(0,1),await service.PurgeAsync(default));
            Assert.Equal(5,await db.OutboxMessages.CountAsync());Assert.Equal(4,await db.InboxMessages.CountAsync());
        }
        finally{await fixture.Query($"DROP SCHEMA \"{schema}\" CASCADE");}
    }
}
