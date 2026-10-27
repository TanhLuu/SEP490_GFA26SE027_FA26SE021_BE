using System.Text.Json;
using BizConnect.PlatformTenant.Domain.Enums;
using BizConnect.PlatformTenant.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace BizConnect.PlatformTenant.IntegrationTests;

[Collection("PostgreSql verification")]
public sealed class SupportSimplificationMigrationTests
{
    [PostgreSqlFact]
    public async Task Migration_preserves_requests_messages_images_and_legacy_details_before_removing_columns()
    {
        using var isolated = new PostgreSqlTestDatabase("20261025225650_AddTenantChangeRequests");
        var schema = new Npgsql.NpgsqlConnectionStringBuilder(isolated.ConnectionString).SearchPath!;
        await using var db = new PlatformTenantDbContext(new DbContextOptionsBuilder<PlatformTenantDbContext>()
            .UseNpgsql(isolated.ConnectionString, options=>options.MigrationsHistoryTable("__EFMigrationsHistory",schema)).Options);
        var now = DateTimeOffset.UtcNow; var company=Guid.NewGuid(); var account=Guid.NewGuid();
        string[] statuses=["OPEN","IN_PROGRESS","WAITING_FOR_AA","RESOLVED","CLOSED","CANCELLED"];
        var ids=new Dictionary<string,Guid>(); var oldMessages=new List<Guid>();
        foreach(var status in statuses)
        {
            var id=Guid.NewGuid(); var message=Guid.NewGuid(); ids[status]=id; oldMessages.Add(message);
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO support_requests (support_request_id, requester_company_id, requester_account_id, category,
                    subject, description, status, created_at, version, source_screen, related_object_id, occurred_at,
                    auto_close_at, reminder_sent_at, closed_at, closed_by_account_id, closure_reason)
                VALUES ({id},{company},{account},'PLATFORM_OTHER',{'Q' + status},'Original description',{status},{now},3,
                    '/old-screen',{company},{now},{now},{now},{now},{account},'NO_RESPONSE');
                INSERT INTO support_messages (message_id, support_request_id, author_account_id, author_role, kind, body, created_at)
                VALUES ({message},{id},{account},'BUSINESS','REPLY','Original message',{now});
                INSERT INTO support_attachments (attachment_id,support_request_id,message_id,uploaded_by_account_id,file_name,content_type,content,created_at)
                VALUES ({Guid.NewGuid()},{id},{message},{account},'evidence.png','image/png',{new byte[12]},{now});
                """);
        }
        var grant=Guid.NewGuid(); var longReason=new string('a',16000);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO support_access_grants (grant_id,support_request_id,granted_to_account_id,scope_code,reason,granted_at,expires_at)
            VALUES ({grant},{ids["OPEN"]},{account},'TENANT_SUPPORT_DIAGNOSTICS',{longReason},{now},{now.AddHours(1)});
            """);
        var obsoleteMessage=Guid.NewGuid(); var eventId=Guid.NewGuid();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO support_messages (message_id,support_request_id,author_role,kind,body,created_at)
            VALUES ({obsoleteMessage},{ids["RESOLVED"]},'SYSTEM','REMINDER','Old reminder',{now});
            """);
        db.OutboxMessages.Add(BizConnect.PlatformTenant.Domain.Entities.OutboxMessage.Create(eventId,"platform.support.notification.v1","SupportRequest",ids["RESOLVED"],1,
            JsonSerializer.Serialize(new {MessageId=obsoleteMessage}),now));
        await db.SaveChangesAsync();

        using var privateFiles=new BizConnect.Testing.TemporaryPrivateFiles();
        await privateFiles.CopyLegacyAsync(db,new BizConnect.Storage.PrivateFileTable("tenant_change_attachments","attachment_id","request_id","tenant-change"),new BizConnect.Storage.PrivateFileTable("support_attachments","attachment_id","support_request_id","support"));
        await db.GetService<IMigrator>().MigrateAsync();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var rows=await db.SupportRequests.AsNoTracking().ToArrayAsync();
        Assert.Equal(6,rows.Length);
        Assert.All(rows,row=> {
            Assert.Equal("Original description",row.Description);
            Assert.Equal(company,row.RequesterCompanyId); Assert.Equal(account,row.RequesterAccountId);
            Assert.Equal(4,row.Version);
        });
        Assert.Equal(SupportRequestStatus.OPEN,rows.Single(r=>r.SupportRequestId==ids["OPEN"]).Status);
        Assert.Equal(SupportRequestStatus.IN_PROGRESS,rows.Single(r=>r.SupportRequestId==ids["WAITING_FOR_AA"]).Status);
        Assert.All(rows.Where(r=>new[]{ids["RESOLVED"],ids["CLOSED"],ids["CANCELLED"]}.Contains(r.SupportRequestId)),r=>Assert.Equal(SupportRequestStatus.RESOLVED,r.Status));
        Assert.Contains("hủy",rows.Single(r=>r.SupportRequestId==ids["CANCELLED"]).ResolutionText);
        Assert.Equal(6,await db.SupportMessages.CountAsync(m=>oldMessages.Contains(m.MessageId)&&m.Body=="Original message"));
        Assert.Equal(6,await db.SupportAttachments.CountAsync());
        // The user explicitly retired these archived kinds; ordinary replies and their images survive.
        Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM support_messages WHERE kind IN ('LEGACY_ACCESS','LEGACY_METADATA')").SingleAsync());
        var outbox=await db.OutboxMessages.AsNoTracking().SingleAsync(e=>e.EventId==eventId);
        Assert.Equal(OutboxMessageStatus.PUBLISHED,outbox.Status);

        await using var connection=new Npgsql.NpgsqlConnection(isolated.ConnectionString); await connection.OpenAsync();
        await using var command=new Npgsql.NpgsqlCommand("SELECT count(*) FROM information_schema.columns WHERE table_schema=@schema AND table_name='support_requests' AND column_name IN ('category','related_object_id','source_screen','occurred_at','auto_close_at','reminder_sent_at','closed_at','closed_by_account_id','closure_reason')",connection);
        command.Parameters.AddWithValue("schema",schema);
        Assert.Equal(0L,(long)(await command.ExecuteScalarAsync())!);
        command.CommandText="SELECT count(*) FROM information_schema.tables WHERE table_schema=@schema AND table_name='support_access_grants'";
        Assert.Equal(0L,(long)(await command.ExecuteScalarAsync())!);
        // Re-running the upgrader does not duplicate archived metadata.
        await db.Database.MigrateAsync();
        Assert.Equal(6,await db.SupportMessages.CountAsync(m=>oldMessages.Contains(m.MessageId)));
    }
}
