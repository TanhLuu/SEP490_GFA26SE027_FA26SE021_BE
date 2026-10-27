using BizConnect.InsightsAudit.Domain;
using BizConnect.InsightsAudit.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;
namespace BizConnect.InsightsAudit.IntegrationTests;
[Collection("PostgreSQL")]
public sealed class EnumPersistenceTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task EnumColumnsKeepStringStorageAndRationaleConstraintRejectsUnknownValues()
    {
        await using var db=fixture.Open();
        var columns=new[]{(typeof(EngagementNarrativeJob),"Status","status"),(typeof(EngagementNarrativeJob),"RationaleSource","rationale_source"),
            (typeof(AuditExportJob),"Status","status"),(typeof(ReportExportJob),"Status","status"),(typeof(AuditEvent),"Category","category"),
            (typeof(AuditEvent),"ActorType","actor_type"),(typeof(MetricSnapshot),"DimensionType","dimension_type"),(typeof(InboxMessage),"Status","status")};
        foreach(var (entity,property,column) in columns){var p=db.Model.FindEntityType(entity)!.FindProperty(property)!;
            Assert.Equal(column,p.GetColumnName());Assert.Equal(typeof(string),p.GetTypeMapping().Converter!.ProviderClrType);}
        await using var tx=await db.Database.BeginTransactionAsync();
        var job=new EngagementNarrativeJob{JobId=Guid.NewGuid(),TenantId=Guid.NewGuid(),CompanyId=Guid.NewGuid(),RequestedByAccountId=Guid.NewGuid(),ClientRequestId=Guid.NewGuid(),RequestedAt=fixture.Clock.Current};
        db.EngagementNarrativeJobs.Add(job);await db.SaveChangesAsync();
        foreach(var source in new RationaleSource?[]{null,RationaleSource.AI,RationaleSource.RULES}){
            job.RationaleSource=source;await db.SaveChangesAsync();db.ChangeTracker.Clear();
            job=await db.EngagementNarrativeJobs.SingleAsync(x=>x.JobId==job.JobId);Assert.Equal(source,job.RationaleSource);Assert.Equal(EngagementJobStatus.QUEUED,job.Status);
        }
        var error=await Assert.ThrowsAsync<PostgresException>(()=>db.Database.ExecuteSqlInterpolatedAsync($"UPDATE \"EngagementNarrativeJob\" SET rationale_source='HUMAN' WHERE job_id={job.JobId}"));
        Assert.Equal("23514",error.SqlState);Assert.Equal("ck_engagement_narrative_rationale_source",error.ConstraintName);
        await tx.RollbackAsync();
    }
}
