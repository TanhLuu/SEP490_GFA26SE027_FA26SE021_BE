using System.Security.Cryptography;
using System.IO.Compression;
using System.Text;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Exports;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class PersistenceWorkflows(DatabaseFixture f)
{
    [Fact] public async Task Migration_MatchesCurrentModelAndKeepsAppendOnlyEvidence()
    {
        await using var db=f.Open();
        var expected=db.Model.GetRelationalModel().Tables.SelectMany(t=>t.Columns.Select(c=>t.Name+"."+c.Name)).Order().ToArray();
        var shape=await db.Database.SqlQueryRaw<string>("SELECT table_name||'.'||column_name AS \"Value\" FROM information_schema.columns WHERE table_schema='public' AND table_name <> '__EFMigrationsHistory' ORDER BY table_name||'.'||column_name").ToArrayAsync();Assert.Equal(expected,shape);
        await f.Store(db).SeedCatalogAsync(default);await f.Store(db).SeedCatalogAsync(default);
        Assert.Equal(ReportingCatalog.Definitions.Select(x=>x.Code).Order(),await db.MetricDefinitions.OrderBy(x=>x.Code).Select(x=>x.Code).ToArrayAsync());
        Assert.Equal(db.Database.GetMigrations(),await db.Database.GetAppliedMigrationsAsync());Assert.False(db.Database.HasPendingModelChanges());
        Assert.False(await db.Database.SqlQueryRaw<bool>("SELECT rolsuper AS \"Value\" FROM pg_roles WHERE rolname=current_user").SingleAsync());
        var e=f.Evidence(Guid.NewGuid());await f.Store(db).IngestAsync(e,default);
        foreach(var sql in new[]{"UPDATE \"AuditEvent\" SET result='FAILURE' WHERE audit_event_id={0}","DELETE FROM \"AuditEvent\" WHERE audit_event_id={0}"})
            Assert.Equal("55000",(await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlRawAsync(sql,e.EventId))).SqlState);
        Assert.Equal("55000",(await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlRawAsync("TRUNCATE \"AuditEvent\""))).SqlState);
        var row=await db.AuditEvents.SingleAsync(x=>x.AuditEventId==e.EventId);row.Result="FAILURE";await Assert.ThrowsAsync<InvalidOperationException>(()=>db.SaveChangesAsync());
    }
    [Fact] public async Task ConcurrentInboxReplay_CommitsExactlyOneEvidence()
    {
        var e=f.Evidence(Guid.NewGuid());
        var results=await Task.WhenAll(Enumerable.Range(0,4).Select(async _=>{await using var db=f.Open();return await f.Store(db).IngestAsync(e,default);}));
        Assert.Single(results,x=>x);await using var check=f.Open();Assert.Equal(1,await check.AuditEvents.CountAsync(x=>x.AuditEventId==e.EventId));Assert.Equal(1,await check.Inbox.CountAsync(x=>x.EventId==e.EventId));
    }
    [Fact] public async Task ConflictingReplayAndUnsafeEvidence_StoreNoPrivatePayload()
    {
        var e=f.Evidence(Guid.NewGuid());await using var db=f.Open();var store=f.Store(db);await store.IngestAsync(e,default);
        await Assert.ThrowsAsync<InsightsFailure>(()=>store.IngestAsync(e with{Result="FAILURE"},default));
        var rejected=e with{EventId=Guid.NewGuid(),Action="Bearer private-token"};await Assert.ThrowsAsync<InsightsFailure>(()=>store.IngestAsync(rejected,default));
        var receipt=await db.Inbox.AsNoTracking().SingleAsync(x=>x.EventId==e.EventId);Assert.DoesNotContain("private-token",receipt.Payload);Assert.False(await db.Inbox.AnyAsync(x=>x.EventId==rejected.EventId));
        Assert.Null((await db.AuditEvents.AsNoTracking().SingleAsync(x=>x.AuditEventId==e.EventId)).Metadata);
    }
    [Fact] public async Task Snapshots_RejectWrongOwnerAndCompareObservedPeriodsWithoutSummingGauges()
    {
        var tenant=Guid.NewGuid();var m=f.Metric(tenant);await using var db=f.Open();var store=f.Store(db);
        await Assert.ThrowsAsync<InsightsFailure>(()=>store.CaptureAsync(m with{Producer="billing-payment-service"},default));
        await store.CaptureAsync(m,default);await store.CaptureAsync(m,default);
        await store.CaptureAsync(m with{Value=5,CapturedAt=m.CapturedAt.AddSeconds(1)},default);
        await store.CaptureAsync(m with{Value=99,CapturedAt=m.CapturedAt.AddMinutes(-1)},default);
        await store.CaptureAsync(m with{Value=2,PeriodStart=m.PeriodStart.AddDays(-1),PeriodEnd=m.PeriodEnd.AddDays(-1),CapturedAt=m.CapturedAt.AddDays(-1)},default);
        var report=await store.ReportAsync(tenant,"MEMBERSHIP",new(m.PeriodStart,m.PeriodEnd),default);
        Assert.Equal(5,Assert.Single(report.Current).Value);Assert.Equal(2,Assert.Single(report.Previous).Value);Assert.Equal(2,await db.MetricSnapshots.CountAsync(x=>x.TenantId==tenant));
        Assert.Empty((await store.ReportAsync(Guid.NewGuid(),"MEMBERSHIP",new(m.PeriodStart,m.PeriodEnd),default)).Current);
    }
    [Fact] public async Task RiskProjection_RejectsStaleAndConflictingTimestampWithoutRecomputingScore()
    {
        var fact=new AiRiskFact(Guid.NewGuid(),Guid.NewGuid(),null,23.4567m,"HIGH",null,f.Clock.Current);await using var db=f.Open();var store=f.Store(db);
        Assert.Equal("APPLIED",await store.RiskAsync(fact,default));Assert.Equal("REPLAY",await store.RiskAsync(fact,default));
        Assert.Equal("STALE",await store.RiskAsync(fact with{Score=1,SourceCalculatedAt=fact.SourceCalculatedAt.AddMinutes(-1)},default));
        await Assert.ThrowsAsync<InsightsFailure>(()=>store.RiskAsync(fact with{Score=1},default));
        await Assert.ThrowsAsync<InsightsFailure>(()=>store.RiskAsync(fact with{Score=101,SourceCalculatedAt=fact.SourceCalculatedAt.AddSeconds(1)},default));
        Assert.Equal(23.4567m,Assert.Single((await store.RisksAsync(fact.TenantId,1,50,default)).Items).Score);
        Assert.Empty((await store.RisksAsync(Guid.NewGuid(),1,50,default)).Items);
        Assert.Single((await store.RisksAsync(fact.TenantId,1,50,default,"HIGH")).Items);
        Assert.Empty((await store.RisksAsync(fact.TenantId,1,50,default,"LOW")).Items);
        Assert.Empty((await store.RisksAsync(fact.TenantId,1,50,default,"UNKNOWN")).Items);
        await Assert.ThrowsAsync<InsightsFailure>(()=>store.RisksAsync(fact.TenantId,1,50,default,"INVALID"));
    }
    [Fact] public async Task AuditSearch_FiltersTenantCorrelationAndRecordsOneBoundedPrivilegedAction()
    {
        var tenant=Guid.NewGuid();var e=f.Evidence(tenant);await using var db=f.Open();var store=f.Store(db);
        await store.IngestAsync(e,default);await store.IngestAsync(f.Evidence(Guid.NewGuid()) with{CorrelationId=e.CorrelationId},default);
        var filter=new AuditFilter(f.Clock.Current.AddDays(-1),f.Clock.Current.AddDays(1),CorrelationId:e.CorrelationId,Size:1);
        var result=await store.SearchAsync(tenant,filter,default);Assert.Equal(1,result.Total);Assert.Equal(e.EventId,Assert.Single(result.Items).AuditEventId);
        await store.PrivilegedAsync(Guid.NewGuid(),tenant,"AUDIT_SEARCH",null,e.CorrelationId,default);
        Assert.Equal(2,(await store.SearchAsync(tenant,filter,default)).Total);
        Assert.Equal(2,(await store.SearchAsync(tenant,filter,default)).Total); // Reading never recursively appends.
    }
    [Theory][InlineData("CSV","MEMBERSHIP")][InlineData("XLSX","MEMBERSHIP")][InlineData("PDF","MEMBERSHIP")]
    [InlineData("CSV","ENGAGEMENT")][InlineData("XLSX","ENGAGEMENT")][InlineData("PDF","ENGAGEMENT")]
    public async Task ReportExport_ProducesRealFilesAndEnforcesScopeRequesterChecksumExpiry(string format,string reportCode)
    {
        var tenant=Guid.NewGuid();var actor=Guid.NewGuid();var m=f.Metric(tenant);var company=Guid.NewGuid();await using var db=f.Open();var store=f.Store(db);
        if(reportCode=="ENGAGEMENT")await store.RiskAsync(new(tenant,company,Guid.NewGuid(),80,"LOW","Observed participation",f.Clock.Current),default);
        else await store.CaptureAsync(m,default);
        var queued=await store.QueueAsync(tenant,actor,new(reportCode,format,new(m.PeriodStart,m.PeriodEnd)),null,default);Assert.Equal("QUEUED",queued.Status);
        await store.ProcessExportsAsync(default);var ready=await store.StatusAsync(queued.Id,false,tenant,actor,default);Assert.Equal("READY",ready!.Status);
        var file=await store.DownloadAsync(queued.Id,false,tenant,actor,default);Assert.NotEmpty(file.Bytes);Assert.Equal(ready.Checksum,Convert.ToHexString(SHA256.HashData(file.Bytes)).ToLowerInvariant());
        if(format=="CSV") {
            var text=Encoding.UTF8.GetString(file.Bytes);Assert.Contains("Metric",text);
            if(reportCode=="ENGAGEMENT"){Assert.Contains(company.ToString(),text);Assert.Contains("LOW",text);Assert.Contains("80",text);Assert.Contains("LATEST_AI_CALCULATION_NOT_PERIOD_SUM",text);}
        } else if(format=="XLSX") {
            using var zip=new ZipArchive(new MemoryStream(file.Bytes));
            using var reader=new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var text=await reader.ReadToEndAsync();Assert.Contains("Metric",text);
            if(reportCode=="ENGAGEMENT"){Assert.Contains(company.ToString(),text);Assert.Contains("LOW",text);Assert.Contains("80",text);}
        } else Assert.StartsWith("%PDF",Encoding.ASCII.GetString(file.Bytes));
        Assert.Null(await store.StatusAsync(queued.Id,false,Guid.NewGuid(),actor,default));Assert.Null(await store.StatusAsync(queued.Id,false,tenant,Guid.NewGuid(),default));
        var original=f.Clock.Current;try{f.Clock.Current=ready.ExpiresAt!.Value;Assert.Equal("EXPIRED",(await store.StatusAsync(queued.Id,false,tenant,actor,default))!.Status);await Assert.ThrowsAsync<InsightsFailure>(()=>store.DownloadAsync(queued.Id,false,tenant,actor,default));await store.ProcessExportsAsync(default);Assert.False(File.Exists(Path.Combine(f.Root,file.FileName)));}finally{f.Clock.Current=original;}
    }
    private sealed class UnavailableFiles:IExportFiles
    {
        public Task WriteAsync(string key,byte[] bytes,CancellationToken ct)=>throw new IOException("Storage unavailable.");
        public Task<byte[]> ReadAsync(string key,CancellationToken ct)=>throw new IOException("Storage unavailable.");
        public void Delete(string key){}
    }
    [Fact] public async Task ExportWorkers_RecoverProcessingAndFailClosedWhenStorageUnavailable()
    {
        var tenant=Guid.NewGuid();var actor=Guid.NewGuid();await using var db=f.Open();var store=f.Store(db);
        var e=f.Evidence(tenant);await store.IngestAsync(e,default);
        var queued=await store.QueueAsync(tenant,actor,null,new(f.Clock.Current.AddDays(-1),f.Clock.Current.AddDays(1),CorrelationId:e.CorrelationId),default);
        var job=await db.AuditExports.SingleAsync(x=>x.AuditExportJobId==queued.Id);job.Status="PROCESSING";await db.SaveChangesAsync();
        var counts=await Task.WhenAll(Enumerable.Range(0,2).Select(async _=>{await using var worker=f.Open();return await f.Store(worker).ProcessExportsAsync(default);}));
        Assert.Equal(1,counts.Sum());var bytes=(await store.DownloadAsync(queued.Id,true,tenant,actor,default)).Bytes;Assert.Contains(e.ResourceId!.Value.ToString(),System.Text.Encoding.UTF8.GetString(bytes));
        var failed=await store.QueueAsync(tenant,actor,null,new(f.Clock.Current.AddDays(-1),f.Clock.Current.AddDays(1)),default);
        await using var brokenDb=f.Open();await f.Store(brokenDb,new UnavailableFiles()).ProcessExportsAsync(default);
        Assert.Equal("FAILED",(await store.StatusAsync(failed.Id,true,tenant,actor,default))!.Status);
        var period=new PeriodFilter(f.Clock.Current.AddDays(-1),f.Clock.Current.AddDays(1));
        var absentTenant=Guid.NewGuid();var absent=await store.QueueAsync(absentTenant,actor,new("ENGAGEMENT","CSV",period),null,default);
        await store.ProcessExportsAsync(default);Assert.Equal("FAILED",(await store.StatusAsync(absent.Id,false,absentTenant,actor,default))!.Status);
        await store.RiskAsync(new(tenant,Guid.NewGuid(),Guid.NewGuid(),80,"LOW",null,f.Clock.Current),default);
        var storageFailure=await store.QueueAsync(tenant,actor,new("ENGAGEMENT","CSV",period),null,default);
        await using var failureDb=f.Open();await f.Store(failureDb,new UnavailableFiles()).ProcessExportsAsync(default);
        Assert.Equal("FAILED",(await store.StatusAsync(storageFailure.Id,false,tenant,actor,default))!.Status);
        await Assert.ThrowsAsync<InsightsFailure>(()=>store.DownloadAsync(storageFailure.Id,false,tenant,actor,default));
    }
}
