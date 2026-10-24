using System.Security.Cryptography;
using System.IO.Compression;
using System.Text;
using BizConnect.InsightsAudit.Application;
using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Infrastructure.Exports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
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
    [Fact] public async Task RemovingUnusedPoliciesPreservesMemberSnapshotsAndAiJobsAndHasSchemaRollback()
    {
        await using var db=f.Open();var migrator=db.GetService<IMigrator>();
        await migrator.MigrateAsync("20261024170000_RetireMemberScore");
        var projections=await db.EngagementRisks.CountAsync();var jobs=await db.EngagementNarrativeJobs.CountAsync();
        async Task RunScript(string text) {await using var connection=new NpgsqlConnection(f.Connection);await connection.OpenAsync();await using var command=new NpgsqlCommand(text,connection);await command.ExecuteNonQueryAsync();}
        var scripts=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../scripts"));
        await RunScript(await File.ReadAllTextAsync(Path.Combine(scripts,"remove-unused-engagement-policies-up.sql")));
        Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema='public' AND table_name IN ('EngagementRiskPolicy','EngagementRiskPolicyWeight','EngagementSignalDefinition')").SingleAsync());
        Assert.Equal(projections,await db.EngagementRisks.CountAsync());Assert.Equal(jobs,await db.EngagementNarrativeJobs.CountAsync());
        Assert.False(db.Database.HasPendingModelChanges());
        await RunScript(await File.ReadAllTextAsync(Path.Combine(scripts,"remove-unused-engagement-policies-down.sql")));
        Assert.Equal(3,await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema='public' AND table_name IN ('EngagementRiskPolicy','EngagementRiskPolicyWeight','EngagementSignalDefinition')").SingleAsync());
        Assert.Equal(1,await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_policies WHERE tablename='EngagementRiskPolicy' AND policyname='bizconnect_tenant_isolation'").SingleAsync());
        Assert.Equal(2,await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_indexes WHERE schemaname='public' AND tablename='EngagementSignalDefinition' AND indexname IN ('AK_EngagementSignalDefinition_code','IX_EngagementSignalDefinition_code')").SingleAsync());
        await migrator.MigrateAsync();await using var refreshed=f.Open();Assert.False(refreshed.Database.HasPendingModelChanges());
    }
    [Fact] public async Task RetireScoreMigrationRemovesColumnsAndRollbackPreservesMemberIdentity()
    {
        await using var db=f.Open();var tenant=Guid.NewGuid();var company=Guid.NewGuid();var membership=Guid.NewGuid();
        db.EngagementRisks.Add(new(){EngagementRiskProjectionId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,MembershipId=membership,SourceCalculatedAt=f.Clock.Current,UpdatedAt=f.Clock.Current});
        await db.SaveChangesAsync();
        var previous=db.Database.GetMigrations().TakeWhile(x=>x!="20261024170000_RetireMemberScore").Last();
        await db.GetService<IMigrator>().MigrateAsync(previous);
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"EngagementRiskProjection\" SET score=87,risk_level='LOW' WHERE tenant_id={tenant}");
        var scripts=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"../../../../../scripts"));
        var jobsBefore=await db.EngagementNarrativeJobs.CountAsync();
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(scripts,"retire-member-score-up.sql")));db.ChangeTracker.Clear();
        Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_schema='public' AND table_name='EngagementRiskProjection' AND column_name IN ('score','risk_level')").SingleAsync());
        var kept=await db.EngagementRisks.SingleAsync(x=>x.TenantId==tenant);Assert.Equal(company,kept.CompanyId);Assert.Equal(membership,kept.MembershipId);
        Assert.Equal(jobsBefore,await db.EngagementNarrativeJobs.CountAsync());
        await db.Database.ExecuteSqlRawAsync(await File.ReadAllTextAsync(Path.Combine(scripts,"retire-member-score-down.sql")));
        Assert.Equal("UNKNOWN",await db.Database.SqlQueryRaw<string>("SELECT risk_level AS \"Value\" FROM \"EngagementRiskProjection\" LIMIT 1").SingleAsync());
        await db.GetService<IMigrator>().MigrateAsync();Assert.False(db.Database.HasPendingModelChanges());
        var retired=await Assert.ThrowsAsync<InsightsFailure>(()=>f.Store(db).ReportAsync(tenant,"ENGAGEMENT",new(f.Clock.Current.AddDays(-1),f.Clock.Current.AddDays(1)),default));
        Assert.Equal("REPORT_NOT_SUPPORTED",retired.Code);
    }
    [Fact] public async Task SupportDashboardKeepsObservedFactsAndPagingWithoutRiskSummaries()
    {
        await using var db=f.Open();var store=f.Store(db);var tenant=Guid.NewGuid();
        foreach(var level in new[]{"LOW","MEDIUM","HIGH","UNKNOWN"})
        {
            var company=Guid.NewGuid();var membership=Guid.NewGuid();
            db.EngagementRisks.Add(new(){EngagementRiskProjectionId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,MembershipId=membership,SourceCalculatedAt=f.Clock.Current,UpdatedAt=f.Clock.Current});
            var facts=new MemberAssessmentFacts(tenant,company,membership,level,[],f.Clock.Current.AddDays(-30),f.Clock.Current,null,false,0,false,null,null,
                MemberAssessmentContract.Codes.Select(c=>new MemberActivity(c,0,null,true)).ToArray());
            var assessment=new MemberAssessment(["Yếu tố quan sát."],["Trao đổi nhu cầu doanh nghiệp."]);
            db.EngagementNarrativeJobs.Add(new(){JobId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,RequestedByAccountId=Guid.NewGuid(),ClientRequestId=Guid.NewGuid(),RequestedAt=f.Clock.Current,
                CompletedAt=f.Clock.Current,Status="SUCCEEDED",AnalysisId=Guid.NewGuid(),EngagementLevel="HIGH",RationaleSource="AI",RationaleText="Model advice",Duplicate=false,
                AssessmentJson=System.Text.Json.JsonSerializer.Serialize(new StoredMemberAssessment(MemberAssessmentContract.Version,facts,assessment),MemberAssessmentContract.Json)});
        }
        await db.SaveChangesAsync();
        // A later historical scored result must not hide the valid support summary.
        var current=await db.EngagementNarrativeJobs.FirstAsync(x=>x.TenantId==tenant);
        db.EngagementNarrativeJobs.Add(new(){JobId=Guid.NewGuid(),TenantId=tenant,CompanyId=current.CompanyId,
            RequestedByAccountId=Guid.NewGuid(),ClientRequestId=Guid.NewGuid(),RequestedAt=f.Clock.Current,
            CompletedAt=f.Clock.Current.AddMinutes(1),Status="SUCCEEDED",AnalysisId=Guid.NewGuid(),EngagementLevel="HIGH",
            RationaleSource="AI",RationaleText="Old scored advice",Duplicate=false,
            AssessmentJson=current.AssessmentJson!.Replace(MemberAssessmentContract.Version,"member-assessment-v1")});
        await db.SaveChangesAsync();
        var first=await store.RisksAsync(tenant,1,1,default);
        Assert.Equal(4,first.Total);Assert.Single(first.Items);Assert.Equal("Yếu tố quan sát.",Assert.Single(first.Items[0].Observations));
        Assert.Empty((await store.RisksAsync(Guid.NewGuid(),1,50,default)).Items);
    }
    [Fact] public async Task DashboardContextMigrationRoundtripPreservesIdentityAndRejectsNonObjectSnapshots()
    {
        await using var db=f.Open();var company=Guid.NewGuid();var tenant=Guid.NewGuid();
        db.EngagementRisks.Add(new(){EngagementRiskProjectionId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,MembershipId=Guid.NewGuid(),SourceCalculatedAt=f.Clock.Current,UpdatedAt=f.Clock.Current,
            ContextJson=System.Text.Json.JsonSerializer.Serialize(new EngagementMemberContext("Doanh nghiệp kiểm thử",[],0,null,null,f.Clock.Current),MemberAssessmentContract.Json)});
        await db.SaveChangesAsync();
        var invalid=await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE \"EngagementRiskProjection\" SET context_json = '[1]'::jsonb WHERE company_id = {company}"));
        Assert.Equal("23514",invalid.SqlState);
        var previous=db.Database.GetMigrations().TakeWhile(x=>x!="20261024130000_EngagementDashboardContext").Last();
        await db.GetService<IMigrator>().MigrateAsync(previous);
        Assert.Equal(0,await db.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_schema='public' AND table_name='EngagementRiskProjection' AND column_name='context_json'").SingleAsync());
        await db.GetService<IMigrator>().MigrateAsync();db.ChangeTracker.Clear();
        var preserved=await db.EngagementRisks.SingleAsync(x=>x.CompanyId==company);
        Assert.Equal(company,preserved.CompanyId);Assert.Equal(tenant,preserved.TenantId);Assert.Null(preserved.ContextJson);
        Assert.False(db.Database.HasPendingModelChanges());
    }
    [Fact] public async Task AiAssessmentJobsPersistAtomicallyAndDoNotExposeAnotherTenantOrFinancialScope()
    {
        await using var db=f.Open();var tenant=Guid.NewGuid();var company=Guid.NewGuid();var actor=Guid.NewGuid();var membership=Guid.NewGuid();
        db.EngagementRisks.Add(new(){EngagementRiskProjectionId=Guid.NewGuid(),TenantId=tenant,CompanyId=company,MembershipId=membership,SourceCalculatedAt=f.Clock.Current,UpdatedAt=f.Clock.Current});await db.SaveChangesAsync();
        var facts=new MemberAssessmentFacts(tenant,company,membership,"Doanh nghiệp kiểm thử",[],f.Clock.Current.AddDays(-30),f.Clock.Current,null,false,0,false,null,null,
            MemberAssessmentContract.Codes.Select(c=>new MemberActivity(c,0,null,true)).ToArray());
        var value=new MemberAssessment(["Yếu tố quan sát."],["Trao đổi nhu cầu doanh nghiệp."]);
        var jobs=new BizConnect.InsightsAudit.Infrastructure.Persistence.EngagementNarrativeJobs(db,f.Clock);var prep=MemberAssessmentContract.Prepare(facts);
        var queued=await jobs.QueueAsync(tenant,company,actor,Guid.NewGuid(),default,prep);
        var job=await db.EngagementNarrativeJobs.SingleAsync(x=>x.JobId==queued.JobId);
        Assert.Equal("UNKNOWN",job.ExpectedLevel);Assert.Equal(prep.InteractionSummaryJson,job.PreparedSummaryJson);
        job.Status="RUNNING";job.LeaseToken=Guid.NewGuid();job.LeaseUntil=f.Clock.Current.AddMinutes(1);await db.SaveChangesAsync();
        await jobs.CompleteAsync(job.JobId,job.LeaseToken.Value,new(Guid.NewGuid(),"LOW","Model advice",false,"AI",value,facts),null,default);
        var page=await f.Store(db).RisksAsync(tenant,1,50,default);Assert.Equal("Yếu tố quan sát.",Assert.Single(Assert.Single(page.Items).Observations));
        Assert.Empty((await f.Store(db).RisksAsync(Guid.NewGuid(),1,50,default)).Items);
        Assert.Null(await jobs.GetAsync(tenant,Guid.NewGuid(),job.JobId,default));
        var finance=facts with{FinancialRead=true,OverdueInvoices=2};
        await db.EngagementNarrativeJobs.Where(x=>x.JobId==job.JobId).ExecuteUpdateAsync(x=>x.SetProperty(j=>j.AssessmentJson,System.Text.Json.JsonSerializer.Serialize(new StoredMemberAssessment(MemberAssessmentContract.Version,finance,value),MemberAssessmentContract.Json)));
        Assert.Null(Assert.Single((await f.Store(db).RisksAsync(tenant,1,50,default)).Items).Assessment);
        var previous=db.Database.GetMigrations().Reverse().Skip(1).First();await db.GetService<IMigrator>().MigrateAsync(previous);await db.GetService<IMigrator>().MigrateAsync();Assert.False(db.Database.HasPendingModelChanges());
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
    public async Task ReportExport_ProducesRealFilesAndEnforcesScopeRequesterChecksumExpiry(string format,string reportCode)
    {
        var tenant=Guid.NewGuid();var actor=Guid.NewGuid();var m=f.Metric(tenant);var company=Guid.NewGuid();await using var db=f.Open();var store=f.Store(db);
        await store.CaptureAsync(m,default);
        var queued=await store.QueueAsync(tenant,actor,new(reportCode,format,new(m.PeriodStart,m.PeriodEnd)),null,default);Assert.Equal("QUEUED",queued.Status);
        await store.ProcessExportsAsync(default);var ready=await store.StatusAsync(queued.Id,false,tenant,actor,default);Assert.Equal("READY",ready!.Status);
        var file=await store.DownloadAsync(queued.Id,false,tenant,actor,default);Assert.NotEmpty(file.Bytes);Assert.Equal(ready.Checksum,Convert.ToHexString(SHA256.HashData(file.Bytes)).ToLowerInvariant());
        if(format=="CSV") {
            var text=Encoding.UTF8.GetString(file.Bytes);Assert.Contains("Metric",text);
        } else if(format=="XLSX") {
            using var zip=new ZipArchive(new MemoryStream(file.Bytes));
            using var reader=new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var text=await reader.ReadToEndAsync();Assert.Contains("Metric",text);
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
        var absentTenant=Guid.NewGuid();var absent=await store.QueueAsync(absentTenant,actor,new("MEMBERSHIP","CSV",period),null,default);
        await store.ProcessExportsAsync(default);Assert.Equal("FAILED",(await store.StatusAsync(absent.Id,false,absentTenant,actor,default))!.Status);
        await store.CaptureAsync(f.Metric(tenant),default);
        var storageFailure=await store.QueueAsync(tenant,actor,new("MEMBERSHIP","CSV",period),null,default);
        await using var failureDb=f.Open();await f.Store(failureDb,new UnavailableFiles()).ProcessExportsAsync(default);
        Assert.Equal("FAILED",(await store.StatusAsync(storageFailure.Id,false,tenant,actor,default))!.Status);
        await Assert.ThrowsAsync<InsightsFailure>(()=>store.DownloadAsync(storageFailure.Id,false,tenant,actor,default));
    }
}
